using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Profiling;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// One match's simulation (ADR 0011), built from Match settings, definition records and a
/// pathfinder. It advances one fixed tick at a time and owns the match RNG and the event RNG, the entity ids and the
/// entities moved in so far (Units, buildings with their factory production, and Deposits), and every Side's Goods behind <see cref="Goods"/>.
/// Keyframes and the state hash come from one walk over that state. The match alone pushes obstacles
/// into the pathfinder: every building's, Construction site's and undepleted Deposit's footprint under
/// its entity id, in entity-id order, applied in one batch per change point, and rebuilt exactly
/// from the walked state after a restore.
/// </summary>
public sealed partial class Match
{
    private readonly DepositField _deposits;

    /// <summary>Exactly one of the two holds the Goods, as the Match mode's logistics say.</summary>
    private readonly SideStockpiles? _stockpiles;
    private readonly LocalStores? _stores;
    private readonly IReadOnlyList<SideId> _sides;
    private ISimulationProfiler? _profiler;
    private long _tick;
    private int _nextEntityId = 1;

    public Match(MatchStartSettings settings, MatchDefinitions definitions, IPathfinder pathfinder)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(pathfinder);
        _places = new PlaceCount(_units, _unitsInside);
        Settings = settings;
        Mode = definitions.ModeOrDefault(settings.Mode);
        definitions = definitions.PlayedIn(Mode);
        Environment = definitions.EnvironmentOrDefault(settings.Environment).PlayedIn(Mode.Id);
        definitions = definitions.WithCostsIn(Environment);
        Mode = definitions.ModeOrDefault(Mode.Id);
        Mode = Mode with { Weather = Environment.Weather ?? Mode.Weather };
        Definitions = definitions;
        Pathfinder = pathfinder;
        _deposits = new DepositField(settings.Map?.Size ?? settings.MapSize, Mode.DepositGrowth, LargestDepositFootprint());
        Random = new MatchRandom(settings.MapSeed);
        EventRandom = MatchRandom.ForEvents(settings.EventSeed);
        BuildGrid = BuildGrid.For(settings);
        _sides = MatchFormats.Sides(settings.Format);
        _victoryRule = VictoryRules.Create(Mode.Victory);
        Factions = FactionsOf(settings, definitions, _sides.Count);
        _scentWindowTicks = LongestScentWindow();
        _oaths = [.. Factions.Select(faction => faction.Oaths != null ? new SideOaths() : null)];
        (Goods, _stockpiles, _stores) = CreateLogistics();
        foreach (SideId side in _sides)
        {
            _stores?.SetMeals(side, FactionOf(side).NeedFor(NeedKind.Food));
        }

        _tiers = CreateTiers();
        _research = CreateResearch();
        _weather = CreateWeather();
        StartPatience();
        _moods = CreateMoods();
        _cover = CreateCover();
        _coverChanges = _cover == null ? null : _deposits.Follow();
        _roads = CreateRoads();
        _fleet = CreateFleet();
        _offers = CreateOffers();
        _offRoadSpeeds = [.. Factions.Select(faction => faction.Roads?.OffRoadSpeed ?? 1f)];
        Control = new SideControl(_sides);
        OpenEconomy();
        _long = Mode.Events?.Open != null ? new Events.LongEventState(_sides.Count) : null;
        OpenMapEvents();
        HoldGladeCards();
        OpenTimedGround();
        if (settings.Map != null)
        {
            // HQs first, in Seat order, so their ids are 1 to the Side count; then the Deposits.
            SpawnHqs(settings.Map);
            SpawnDeposits(settings.Map);
            OpenGlades(settings.Map);
            OpenPeoples(settings.Map);
            StandExchange(settings.Map);
            ChooseLandings(settings.Map);
            PlanGladeCalls();
            Pathfinder.ApplyChanges();
        }

        UpdateWorths();

        Fog = new FogOfWar(this, _deposits);
        Fog.DiscoverKnownEnemyHqs();
        if (settings.Map != null)
        {
            // Then the opening Units, Side by Side in Seat order.
            SpawnOpeningUnits();
            SpawnStartingCarts();
            BuildOpeningPosts();
            BuildOpeningHearths();
            SendOutFolk();
            LayPlaces();
            LayMovingPieces();
            SettleWildlife();
        }

        StartCountingDeeds();

        // A view taken before the first tick shows what each Team sees from the start.
        Fog.Refresh();
    }

    public MatchStartSettings Settings { get; }

    /// <summary>What the match plays with: the definitions it was made from, as its <see cref="Mode"/> plays them (<see cref="MatchDefinitions.PlayedIn"/>).</summary>
    public MatchDefinitions Definitions { get; }

    /// <summary>The Match mode the match is played in. Fixed when the match is made, so not part of the walked state.</summary>
    public MatchModeRecord Mode { get; }

    /// <summary>The Environment the match is played in, with the Raw resources of its Match mode. Fixed when the match is made, so not part of the walked state.</summary>
    public EnvironmentRecord Environment { get; }

    /// <summary>The Faction each Side plays, in Seat order. Fixed when the match is made, so not part of the walked state.</summary>
    public ValueList<FactionRecord> Factions { get; }

    /// <summary>The Build grid buildings and Deposits snap to (ADR 0014).</summary>
    public BuildGrid BuildGrid { get; }

    /// <summary>The match's pathfinder over the Map.</summary>
    public IPathfinder Pathfinder { get; }

    /// <summary>
    /// Optional profiler hook (null by default). Never part of match state, keyframes or state
    /// hashes; assigning it also wires <see cref="DotRecastPathfinder.Profiler"/> when applicable.
    /// </summary>
    public ISimulationProfiler? Profiler
    {
        get => _profiler;
        set
        {
            _profiler = value;
            if (Pathfinder is DotRecastPathfinder dotRecast)
            {
                dotRecast.Profiler = value;
            }
        }
    }

    /// <summary>The Map the match is played on as it is now, without the rocks that are gone, if it has one. <see cref="MatchStartSettings.Map"/> is the one it began on.</summary>
    public GeneratedMap? Map => _openedMap ?? Settings.Map;

    /// <summary>The Faction <paramref name="side"/> plays: what it may place and grow to.</summary>
    public FactionRecord FactionOf(SideId side)
    {
        for (int i = 0; i < _sides.Count; i++)
        {
            if (_sides[i] == side)
            {
                return Factions[i];
            }
        }

        throw new ArgumentOutOfRangeException(nameof(side), side, "The match has no such Side.");
    }

    /// <summary>The match's Fog of war: each Team's sight and memory, and the sight rules.</summary>
    public FogOfWar Fog { get; }

    /// <summary>The match's source of gameplay randomness, but for neutral things and events (<see cref="EventRandom"/>).</summary>
    public MatchRandom Random { get; }

    /// <summary>How many ticks the match has run.</summary>
    public long Tick => _tick;

    /// <summary>
    /// Goes up by one at every <see cref="RestoreKeyframe"/>. Views keep the epoch they drew and fully
    /// resync when it moves. Not match state: neither keyframed nor hashed.
    /// </summary>
    public int ViewEpoch { get; private set; }

    /// <summary>The only door to every Side's Goods: charges, deposits and what is available.</summary>
    public ILogistics Goods { get; }

    /// <summary>Every Deposit, depleted ones included, in entity-id order.</summary>
    public IReadOnlyList<DepositState> Deposits => _deposits;

    public bool TryGetDeposit(EntityId id, out DepositState deposit)
    {
        return _deposits.TryGet(id, out deposit!);
    }

    public DepositState GetDeposit(EntityId id)
    {
        return _deposits.TryGet(id, out DepositState? deposit)
            ? deposit
            : throw new KeyNotFoundException($"The match has no Deposit {id}.");
    }

    /// <summary>
    /// Adds a Deposit of <paramref name="good"/> holding <paramref name="yield"/>, snapped onto the
    /// Build grid (ADR 0014) nearest <paramref name="position"/> so its footprint covers whole cells.
    /// </summary>
    public EntityId AddDeposit(DefinitionId good, Vector3 position, int yield)
    {
        EntityId id = CreateDeposit(good, BuildGrid.SnapFootprint(position, Settings.ClusterDepositFootprint), yield).Id;
        Pathfinder.ApplyChanges();
        return id;
    }

    /// <summary>Adds a piece of the Environment's fill <paramref name="fill"/> as it is at <paramref name="density"/>, snapped onto the Build grid nearest <paramref name="position"/>.</summary>
    public EntityId AddFill(DefinitionId fill, Vector3 position, FillDensity density)
    {
        FillRecord record = Environment.FindFill(fill) ?? throw new ArgumentException($"The match has no fill \"{fill}\".", nameof(fill));
        EntityId id = CreateFill(record, BuildGrid.SnapFootprint(position, record.Footprint), density).Id;
        Pathfinder.ApplyChanges();
        return id;
    }

    /// <summary>Takes up to <paramref name="amount"/> Yield out of Deposit <paramref name="id"/>; returns how much came out.</summary>
    public int ExtractFromDeposit(EntityId id, int amount)
    {
        return Extract(GetDeposit(id), amount);
    }

    /// <summary>
    /// Takes up to <paramref name="amount"/> Yield out of <paramref name="deposit"/>. A Deposit this
    /// depletes leaves the navmesh with a tick's other removals, once it has its turn (Match.NavmeshTurns.cs). A Renewable one may return (Match.DepositGrowth.cs).
    /// </summary>
    private int Extract(DepositState deposit, int amount)
    {
        bool stood = !deposit.IsDepleted;
        int extracted = deposit.Extract(amount, Mode.DepositGrowth);
        if (stood && deposit.IsDepleted)
        {
            DropLoose(deposit);
            _leaving.Add(deposit.Id);
            if (deposit.PlaceGood != null)
            {
                AddStrangePlace(StrangePlaceKind.EmptyDeposit, deposit.Position);
            }
        }

        return extracted;
    }

    /// <summary>The footprint Deposit <paramref name="deposit"/> cuts out of the navmesh.</summary>
    private static NavFootprint FootprintOf(DepositState deposit) => new(deposit.Position, deposit.Footprint);

    /// <summary>A hash of the whole match state (ADR 0009), from the same walk as <see cref="CaptureKeyframe"/>.</summary>
    public ulong ComputeStateHash()
    {
        ISimulationProfiler? profiler = _profiler;
        if (profiler == null)
        {
            HashingWalker hasher = new();
            Walk(hasher);
            return hasher.Value;
        }

        profiler.BeginSection(SimulationProfileSection.StateHashing);
        try
        {
            HashingWalker hasher = new();
            Walk(hasher);
            return hasher.Value;
        }
        finally
        {
            profiler.EndSection(SimulationProfileSection.StateHashing);
        }
    }

    /// <summary>The whole match state now, between two ticks.</summary>
    public SimulationKeyframe CaptureKeyframe()
    {
        KeyframeWriter writer = new();
        Walk(writer);
        return new SimulationKeyframe(_tick, ComputeStateHash(), writer.ToArray());
    }

    /// <summary>Puts the match back to <paramref name="keyframe"/>, earlier or later than now, and bumps <see cref="ViewEpoch"/>.</summary>
    public void RestoreKeyframe(SimulationKeyframe keyframe)
    {
        ArgumentNullException.ThrowIfNull(keyframe);
        KeyframeReader reader = new(keyframe.CopyState());
        Walk(reader);
        reader.EnsureFinished();
        ForgetTickInProgress();
        _ways.Clear();
        _shownDebtLimits.Clear();
        ViewEpoch++;
    }

    /// <summary>
    /// The one walk over the match state. Order: tick, RNG, event RNG, next entity id, the navigation version, the buildings and the Deposits that are about to leave the navmesh, every Side's Goods (Sides
    /// in Seat order, Goods in their authored order, or every store and load on its way), the roads and Carts of a mode that has them, the Deposits in entity-id order, then
    /// the starting HQs (Seat order), the buildings in entity-id order and the Units in entity-id
    /// order (place, HP, movement and path, Order queue, Worker Order and cargo), then the Units inside buildings alike, then each Side's Hero and respawn timer, the storms and portals, the Piles, the Oaths of each Side whose Faction swears them, the deliveries a Hero may still smell, which Seats give Orders for which Sides in a mode where that changes, the economy of a mode that has one, the power of one that has that, the Tiers of one that has those, the rest that long shifts take, the meals, the batteries, the Weather and the moods of one that has them, which Deposits are young where they grow up, the offers, the Map events and the Glades of a mode that has them, who clears what and what burns in a match with a fill, the animals and special places of a world that has some,
    /// then each Team's Fog of war in Team order (cells as runs,
    /// found Deposits, last-seen Yields, found enemy buildings, timed reveals; all in entity-id order),
    /// then the <see cref="Victory.MatchOutcome"/> with the HQ losses and Surrenders not yet evaluated,
    /// and last the orders queued for the next tick. Each building carries its factory production and arrivals.
    /// </summary>
    private void Walk(IStateWalker walker)
    {
        walker.Walk(ref _tick);
        ulong random = Random.State;
        walker.Walk(ref random);
        ulong eventRandom = EventRandom.State;
        walker.Walk(ref eventRandom);
        walker.Walk(ref _nextEntityId);
        int navigationVersion = Pathfinder.NavigationVersion;
        walker.Walk(ref navigationVersion);
        List<EntityId> pendingRemovals = WalkPendingRemovals(walker);
        WalkLeavingDeposits(walker);
        _stockpiles?.Walk(walker);
        _stores?.Walk(walker);
        WalkRoads(walker);
        WalkCarts(walker);

        int depositCount = _deposits.Count;
        walker.Walk(ref depositCount);
        if (walker.IsReading)
        {
            _deposits.Clear();
            for (int i = 0; i < depositCount; i++)
            {
                DepositState deposit = new();
                deposit.Walk(walker, Environment.Fills, Settings.ClusterDepositFootprint);
                _deposits.Add(deposit);
            }

            Random.Restore(random);
            EventRandom.Restore(eventRandom);
            WalkBuildings(walker);
            WalkUnits(walker);
            WalkUnitsInside(walker);
            WalkHeroes(walker);
            WalkAbilityAreas(walker);
            WalkPiles(walker);
            WalkOaths(walker);
            WalkDeliveries(walker);
            WalkControl(walker);
            WalkEconomy(walker);
            WalkPower(walker);
            WalkTiers(walker);
            WalkResearch(walker);
            WalkKnowHow(walker);
            WalkWorkshops(walker);
            WalkMeals(walker);
            WalkBatteries(walker);
            WalkHurt(walker);
            WalkPosts(walker);
            WalkAir(walker);
            WalkWarmth(walker);
            WalkSurges(walker);
            WalkSupply(walker);
            WalkWeather(walker);
            WalkMood(walker);
            WalkCare(walker);
            WalkYouth(walker);
            WalkOffers(walker);
            WalkMapEvents(walker);
            WalkGlades(walker);
            WalkClearing(walker);
            WalkFires(walker);
            WalkSightings(walker);
            WalkWildlife(walker);
            WalkPlaces(walker);
            WalkComingDeposits(walker);
            WalkTimedGround(walker);
            WalkPatience(walker);
            RestoreNavigation(navigationVersion, pendingRemovals);
            FindShutGates();
            Fog.Walk(walker);
            WalkOutcome(walker);
            WalkPendingOrders(walker);
            RefreshRuins();
            return;
        }

        foreach (DepositState deposit in _deposits)
        {
            deposit.Walk(walker, Environment.Fills, Settings.ClusterDepositFootprint);
        }

        WalkBuildings(walker);
        WalkUnits(walker);
        WalkUnitsInside(walker);
        WalkHeroes(walker);
        WalkAbilityAreas(walker);
        WalkPiles(walker);
        WalkOaths(walker);
        WalkDeliveries(walker);
        WalkControl(walker);
        WalkEconomy(walker);
        WalkPower(walker);
        WalkTiers(walker);
        WalkResearch(walker);
        WalkKnowHow(walker);
        WalkWorkshops(walker);
        WalkMeals(walker);
        WalkBatteries(walker);
        WalkHurt(walker);
        WalkPosts(walker);
        WalkAir(walker);
        WalkWarmth(walker);
        WalkSurges(walker);
        WalkSupply(walker);
        WalkWeather(walker);
        WalkMood(walker);
        WalkCare(walker);
        WalkYouth(walker);
        WalkOffers(walker);
        WalkMapEvents(walker);
        WalkGlades(walker);
        WalkClearing(walker);
        WalkFires(walker);
        WalkSightings(walker);
        WalkWildlife(walker);
        WalkPlaces(walker);
        WalkComingDeposits(walker);
        WalkTimedGround(walker);
        WalkPatience(walker);
        Fog.Walk(walker);
        WalkOutcome(walker);
        WalkPendingOrders(walker);
    }

    /// <summary>The logistics the Match mode names. A Stockpile holds each Side's opening Goods; without one the HQ gets them when it is there.</summary>
    private (ILogistics Goods, SideStockpiles? Stockpiles, LocalStores? Stores) CreateLogistics()
    {
        switch (Mode.Logistics)
        {
            // Freight changes what a delivery costs, not where Goods lie.
            case LogisticsKind.SideStockpile or LogisticsKind.FreightedStockpile:
                SideStockpiles stockpiles = new(_sides, Definitions.Goods, [.. Factions.Select(OpeningGoodsOf)]);
                return (stockpiles, stockpiles, null);
            case LogisticsKind.LocalStores when Mode.Stores is LocalStoresRecord rules:
                LocalStores stores = new(_sides, Definitions.Goods, rules, hasFronts: Mode.Supply != null, hasOffers: Mode.Offers != null, hasShelves: HasKnowHow, hasResearch: Mode.Research != null, building => _buildingsById.TryGetValue(building, out BuildingState? state) ? Definitions.GetBuilding(state.Definition) : null);
                return (stores, null, stores);
            default:
                throw new InvalidOperationException($"Unknown logistics {Mode.Logistics}.");
        }
    }

    private static ValueList<FactionRecord> FactionsOf(MatchStartSettings settings, MatchDefinitions definitions, int sideCount)
    {
        if (settings.Factions.Count == 0)
        {
            return [.. Enumerable.Repeat(definitions.Factions[0], sideCount)];
        }

        if (settings.Factions.Count != sideCount)
        {
            throw new ArgumentException($"The match has {sideCount} Sides but names {settings.Factions.Count} Factions.", nameof(settings));
        }

        return
        [
            .. settings.Factions.Select(id => definitions.HasFaction(id)
                ? definitions.GetFaction(id)
                : throw new ArgumentException($"The match has no Faction \"{id}\".", nameof(settings))),
        ];
    }

    private void SpawnDeposits(GeneratedMap map)
    {
        foreach (GeneratedCluster cluster in map.Clusters)
        {
            int yield = DepositYieldOf(cluster.Good);
            foreach (Vector3 position in cluster.Deposits)
            {
                CreateDeposit(cluster.Good, position, yield);
            }
        }

        if (map.Fill is GeneratedFill laid)
        {
            for (int i = 0; i < laid.Pieces.Count; i++)
            {
                DefinitionId id = laid.FillOf(i);
                FillRecord fill = Environment.FindFill(id) ?? throw new ArgumentException($"The Map has fill \"{id}\", which Environment \"{Environment.Id}\" doesn't.");
                CreateFill(fill, laid.Pieces[i], laid.Density);
            }
        }
    }

    private DepositState CreateDeposit(DefinitionId good, Vector3 position, int yield)
    {
        DepositState deposit = new(AllocateId(), good, position, SimMath.Max(1, yield), DepositKindOf(good), Settings.ClusterDepositFootprint);
        _deposits.Add(deposit);
        EnterNavmesh(deposit);
        return deposit;
    }

    private DepositState CreateFill(FillRecord fill, Vector3 position, FillDensity density)
    {
        int amount = fill.At(density).Amount;
        int yield = amount == 0 ? 0 : SimMath.Max(1, ScaledYield(amount));
        DepositState deposit = new(
            AllocateId(), fill.Good, position, yield, ComesBack(fill) ? fill.Kind : DepositKind.Finite, fill.Footprint, fill, NumberOf(fill));
        _deposits.Add(deposit);
        EnterNavmesh(deposit);
        return deposit;
    }

    /// <summary>Which of the Environment's fills <paramref name="fill"/> is, counted from 1.</summary>
    private int NumberOf(FillRecord fill)
    {
        int number = 1;
        while (Environment.Fills[number - 1].Id != fill.Id)
        {
            number++;
        }

        return number;
    }

    private Vector2 LargestDepositFootprint()
    {
        Vector2 largest = Settings.ClusterDepositFootprint;
        foreach (FillRecord fill in Environment.Fills)
        {
            largest = Vector2.Max(largest, fill.Footprint);
        }

        return largest;
    }

    private EntityId AllocateId() => new(_nextEntityId++);

    /// <summary>One Deposit's Yield of <paramref name="good"/> under the Deposit yield multiplier, rounded down.</summary>
    private int DepositYieldOf(DefinitionId good)
    {
        int own = Environment.OwnYieldOf(good);
        return ScaledYield(own > 0 ? own : Definitions.GetGood(good).DepositYield);
    }

    /// <summary>Ignores float noise just below a whole number, as the game's Match settings do.</summary>
    private int ScaledYield(int authored) => (int)SimMath.Floor(authored * (double)Settings.DepositYieldMultiplier + 1e-4);
}
