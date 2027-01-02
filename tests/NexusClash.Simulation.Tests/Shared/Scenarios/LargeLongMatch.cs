using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>How large a <see cref="LargeLongMatch"/> is.</summary>
internal sealed record LargeLongMatchSize
{
    /// <summary>The Units of each Side, half of which haul. Its Carts come on top.</summary>
    public int Units { get; init; } = 80;

    /// <summary>The Carts of each Side, each with a Worker on top of its Units. They have roads of their own.</summary>
    public int Carts { get; init; } = 15;

    /// <summary>What every Side plays; Clankers without one.</summary>
    public DefinitionId? Faction { get; init; }

    /// <summary>How many of each Side's Units work in its machines instead of fighting, for a Faction whose machines need a crew.</summary>
    public int Crews { get; init; }

    /// <summary>True when Dirt and Paved roads with a Rail-bed among them run through every Capital, about a thousand cells each.</summary>
    public bool HasRoads { get; init; }

    /// <summary>True when every Capital has Generators with fuel for the whole measurement, a net of Pylons and an Accumulator.</summary>
    public bool HasPower { get; init; }

    /// <summary>What each Capital has beside its first Depot, where the Faction can place it.</summary>
    public IReadOnlyList<DefinitionId> Served { get; init; } = [];

    /// <summary>The Map event that comes first, where it matters which one does.</summary>
    public DefinitionId? FirstEvent { get; init; }

    /// <summary>True when every fighter attacks towards the middle of the Map; else they stand by their HQ.</summary>
    public bool IsBattle { get; init; }

    /// <summary>True when every Side studies and works in all the ways that research opens. Its Study Hall needs power.</summary>
    public bool HasResearch { get; init; }

    /// <summary>The same buildings and Units as with <see cref="HasResearch"/> on the same places, but no Side knows or studies anything, and nothing that research opens is asked for or supplied.</summary>
    public bool IsResearchIdle { get; init; }
}

/// <summary>
/// The most a Long match may have to carry (#166): four Capitals on the largest Map, with Cliffs and Obstacles. Half of
/// each Side's Units haul for its HQ and Depots, which have room and Goods without end, a few gather and the others fight.
/// Carts bring Goods from the HQ to every Depot and others back.
/// </summary>
internal static partial class LargeLongMatch
{
    public static readonly DefinitionId Mode = new("long_combined");
    public static readonly DefinitionId Forest = new("forest_world");
    public static readonly DefinitionId MineralPlanet = new("mineral_planet");
    public static readonly DefinitionId LongFrost = new("long_frost");
    public static readonly DefinitionId BreakerFields = new("breaker_fields");
    public static readonly DefinitionId RestlessDunes = new("restless_dunes");
    public static readonly DefinitionId DrownedMoor = new("drowned_moor");
    public static readonly DefinitionId HollowBelow = new("hollow_below");
    public static readonly DefinitionId BrokenSky = new("broken_sky");
    public static readonly DefinitionId CinderReach = new("cinder_reach");
    public static readonly DefinitionId OldWanderer = new("old_wanderer");

    private static readonly DefinitionId _depot = new("depot");
    private const int Gatherers = 14;

    /// <summary>Not the most a Depot of the game takes, so that the stage stays the same when that is tuned and its times can be compared.</summary>
    private const int HaulersADepot = 6;

    /// <summary>What stands in a Capital besides the Stations; what the world has no work for is left out.</summary>
    private static readonly DefinitionId[] _capital =
    [
        .. ((string[])[
            "metal_factory", "robot_factory", "munitions_factory", "switch_room", "turret", "turret", "turret", "sawmill", "sawmill", "stone_saw",
            "brickworks", "toolmaker", "farm", "farm", "boar_pen", "cookhouse", "bakery", "paste_vats", "weaver", "glassworks", "apothecary",
            "parts_workshop", "instrument_maker", "steelworks", "engine_works", "core_foundry", "ice_melter", "still",
        ]).Select(id => new DefinitionId(id)),
    ];

    /// <summary>The Raw resources each Side has a Station for, where the world has them.</summary>
    private static readonly DefinitionId[] _gathered = [.. ((string[])["wood", "petrified_wood", "ore", "crystal", "stone"]).Select(id => new DefinitionId(id))];

    /// <summary>The largest Map the generator makes, with raised ground and Obstacles.</summary>
    public static MapSettings Map => TestMapSettings.Standard(MapShape.Square, TestMapRules.Shipped().MaxMapSide, TestMapRules.Shipped().MaxMapSide)
        with
    { ElevationLevels = 2, ElevationCoverage = 30, ObstacleDensity = 15 };

    public static ScenarioBuilder Declare(MatchFormat format, int seed, LargeLongMatchSize size, DefinitionId? world = null)
    {
        var builder = ScenarioBuilder.OnGeneratedMap(seed, format);
        if (size.Faction is DefinitionId faction)
        {
            builder.WithFactions([.. builder.Sides.Select(_ => faction)]);
        }

        if (size.FirstEvent is DefinitionId mapEvent)
        {
            builder.WithFirstEvent(mapEvent);
        }

        Lazy<Match>? atWork = size.IsResearchIdle ? new(() => Declare(format, seed, size with { IsResearchIdle = false, HasResearch = true }, world).Build().Match) : null;

        // The Hollow Below has too little Ore and Water for two Starter Clusters for each of four Sides.
        MapSettings map = world == HollowBelow ? Map with { StarterClustersPerSide = 1 } : Map;
        return builder.InOpenCountry().WithMapSettings(map).InMode(Mode).InWorld(world ?? Forest)
            .ForEachSide((b, side) => b
                .AtTier(side, LongTiers.Capital)
                .WithStep(match => BuildCapital(match, side, size.Units / 2, size.Served))
                .WithStep(match => AddPower(match, side, size.HasPower))
                .WithStep(match => ScenarioStaging.SpawnNearHq(match, side, FighterOf(match, side), (size.Units / 2) - Gatherers - size.Crews, loaded: true, side))
                .WithStep(match => AddWorkers(match, side, Gatherers + size.Carts))
                .WithStep(match => AddHaulers(match, side, size.Units / 2))
                .WithStep(match => AddCrews(match, side, size.Crews))
                .WithStep(match => AddCarts(match, side, size.Carts))
                .WithStep(match => AddResearch(match, side, size.HasResearch))
                .WithStep(match => AddIdleResearch(match, side, atWork?.Value)))
            .WithDriver(() => new Traffic(size));
    }

    /// <summary>Whoever a Side's match begins with: they gather, haul and pull.</summary>
    public static DefinitionId WorkerOf(Match match, SideId side) => match.FactionOf(side).OpeningUnits[0].Unit;

    private static DefinitionId FighterOf(Match match, SideId side) =>
        match.Definitions.Units.Any(unit => unit.Id == StageScenarios.CombatRobot) && match.FactionOf(side).Power != null ? StageScenarios.CombatRobot : new DefinitionId("guard");

    /// <summary>What the Map generator makes of <paramref name="settings"/> for such a match, past every cache.</summary>
    public static MapGenerationResult GenerateMap(MapSettings settings, MatchFormat format, int seed, DefinitionId world)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        EnvironmentRecord environment = shipped.EnvironmentOrDefault(world);
        MapGenerationRules rules = shipped.ModeOrDefault(Mode).ApplyTo(environment.PlayedIn(Mode).ApplyTo(TestMapRules.Shipped())) with { Format = format };
        return MapGenerator.Generate(environment.Fit(settings, Mode), seed, rules);
    }

    /// <summary>The Depots stand among the other buildings, as many as <paramref name="haulers"/> need beside the HQ.</summary>
    private static void BuildCapital(Match match, SideId side, int haulers, IReadOnlyList<DefinitionId> served)
    {
        FactionRecord faction = match.FactionOf(side);
        foreach (DefinitionId good in _gathered.Where(good => match.Deposits.Any(deposit => deposit.Good == good)))
        {
            ScenarioStaging.AddStation(match, side, good, workers: 0);
        }

        DefinitionId[] capital = [.. _capital.Where(faction.CanPlace)];
        int depots = ((haulers + HaulersADepot - 1) / HaulersADepot) - 1;
        for (int i = 0; i < capital.Length; i++)
        {
            if (i * depots / capital.Length != (i - 1) * depots / capital.Length || i == 1)
            {
                Add(_depot);
            }

            foreach (DefinitionId building in i == 1 ? served.Where(faction.CanPlace) : [])
            {
                ScenarioStaging.AddNearDepot(match, side, building);
            }

            Add(capital[i]);
        }

        // An island has no room for all of it.
        void Add(DefinitionId building)
        {
            if (ScenarioStaging.TryAddNearHq(match, side, building, finished: true, reach: 70f) == null && match.Environment.TimedGround?.Land?.Islands == null)
            {
                throw new InvalidOperationException($"No room for {side}'s {building} beside its HQ.");
            }
        }
    }

    /// <summary>More than its machines want, from Pylons wherever between the buildings there is room.</summary>
    private static void AddPower(Match match, SideId side, bool isWanted)
    {
        if (!isWanted)
        {
            return;
        }

        FactionRecord faction = match.FactionOf(side);
        string[] parts = [.. Enumerable.Repeat("pylon", 24), .. Enumerable.Repeat("pylon_high", 4), .. Enumerable.Repeat("generator", 6), "accumulator", "clanker_accumulator"];
        foreach (DefinitionId part in parts.Select(part => new DefinitionId(part)).Where(faction.CanPlace))
        {
            ScenarioStaging.AddNearHq(match, side, part, finished: true, reach: 70f);
        }

        foreach (BuildingState generator in match.Buildings.Where(building => building.Side == side && match.Definitions.IsGenerator(building.Definition)))
        {
            match.StageGoods(generator.Id, StoreRole.InTray, match.ActiveRecipeOf(generator)!.Inputs.Times(50));
        }
    }

    /// <summary>Has every HQ and Depot of <paramref name="side"/> full of Goods and its share of <paramref name="count"/> haulers standing beside it.</summary>
    private static void AddHaulers(Match match, SideId side, int count)
    {
        foreach (BuildingStores at in match.Stores!.Buildings.Where(at => at.Side == side && at.Depot != null))
        {
            CartColony.Stock(match, at.Building);
            at.Haulers = Math.Min(count, HaulersADepot);
            ScenarioStaging.SpawnNear(match, side, WorkerOf(match, side), at.Haulers, at.Position, 2.5f);
            count -= at.Haulers;
        }
    }

    /// <summary>Sends <paramref name="count"/> Workers into the machines whose crews are full first.</summary>
    private static void AddCrews(Match match, SideId side, int count)
    {
        foreach (BuildingState machine in match.Buildings.Where(building => building.Side == side && match.Definitions.GetBuilding(building.Definition).IsAutomaticFactory).ToArray())
        {
            int hands = Math.Min(count, match.Definitions.GetBuilding(machine.Definition).Places);
            if (hands > 0)
            {
                IReadOnlyList<EntityId> crew = ScenarioStaging.SpawnNear(match, side, WorkerOf(match, side), hands, machine.Position, 3.5f);
                match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.Crew, side, crew, machine.Id));
                count -= hands;
            }
        }
    }

    private static void AddCarts(Match match, SideId side, int carts)
    {
        if (carts > 0)
        {
            CartColony.AddLines(match, side, carts);
        }
    }

    /// <summary>A net of roads every 16 m round the HQ. What stands in the way leaves a gap.</summary>
    private static void LayRoads(Match match, SideId side, IOrderSink sink)
    {
        const int reach = 40;
        BuildGrid grid = match.BuildGrid;
        grid.TryCellAt(match.GetBuilding(match.StartingHqOf(side)).Position, out int middleX, out int middleZ);
        for (int along = -reach; along <= reach; along += 16)
        {
            RoadKind kind = along == -8 ? RoadKind.RailBed : along % 32 == 8 ? RoadKind.Paved : RoadKind.Dirt;
            sink.Submit(side, MatchOrder.PlaceRoad(side, kind, Within(-reach, along), Within(reach, along)));
            sink.Submit(side, MatchOrder.PlaceRoad(side, along == -8 ? RoadKind.Paved : kind, Within(along, -reach), Within(along, reach)));
        }

        (int X, int Z) Within(int x, int z) => (Math.Clamp(middleX + x, 0, grid.CellsX - 1), Math.Clamp(middleZ + z, 0, grid.CellsZ - 1));
    }

    /// <summary>Fills <paramref name="side"/>'s Workers up to <paramref name="count"/>, and sends the first ones gathering.</summary>
    private static void AddWorkers(Match match, SideId side, int count)
    {
        int have = match.Units.Count(unit => unit.Side == side && unit.Gathering != null);
        ScenarioStaging.SpawnNearHq(match, side, WorkerOf(match, side), count - have, loaded: false, side);
        EntityId[] workers = [.. match.Units.Where(unit => unit.Side == side && unit.Gathering != null).Take(Gatherers).Select(unit => unit.Id)];
        BuildingState[] stations = [.. match.Buildings.Where(building => building.Side == side && match.Definitions.GetBuilding(building.Definition).StationGood != null)];
        for (int i = 0; i < stations.Length; i++)
        {
            EntityId[] crew = [.. workers.Where((_, index) => index % stations.Length == i)];
            match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.AssignWorker, side, crew, stations[i].Id));
        }
    }

    /// <summary>
    /// Lays the net of roads and sends the fighters of every Side into battle, where the size asks for them.
    /// Like a Bot's, what it remembers is not match state.
    /// </summary>
    private sealed class Traffic(LargeLongMatchSize size) : IOrderSource
    {
        private const int AttackEveryTicks = 90;

        /// <summary>From this tick on each Side sees its base, where alone its roads are there at once.</summary>
        private const int FogHasLifted = 5;

        private readonly List<(SideId Side, EntityId[] Units)> _armies = [];
        private bool _isReady;

        public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
        {
            if (phase != MatchOrderPhase.BetweenTicks)
            {
                return;
            }

            if (!_isReady)
            {
                _isReady = true;
                foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
                {
                    Plan(match, side);
                }
            }

            if (size.HasRoads && match.Tick == FogHasLifted)
            {
                foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
                {
                    LayRoads(match, side, sink);
                }
            }

            if (size.IsBattle && match.Tick % AttackEveryTicks == 0)
            {
                foreach ((SideId side, EntityId[] units) in _armies)
                {
                    EntityId[] alive = [.. units.Where(id => match.TryGetUnit(id, out UnitState unit) && unit.IsAlive)];
                    if (alive.Length > 0)
                    {
                        sink.Submit(side, MatchOrder.GroupMove(MatchOrderKind.AttackMove, side, alive, Vector3.Zero, 1.6f, 0.5f));
                    }
                }
            }
        }

        private void Plan(Match match, SideId side) =>
            _armies.Add((side, [.. match.Units.Where(unit => unit.Side == side && unit.Definition == FighterOf(match, side)).Select(unit => unit.Id)]));
    }
}
