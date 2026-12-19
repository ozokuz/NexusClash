using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// One match's simulation (ADR 0011), built from Match settings, definition records and a
/// pathfinder. It advances one fixed tick at a time and owns the match RNG, the entity ids and the
/// entities moved in so far (Robots, buildings with their factory production, and Deposits), and every Side's Goods behind <see cref="Goods"/>.
/// Keyframes and the state hash come from one walk over that state. Building footprints go into the
/// pathfinder under their entity ids; the game still pushes the Deposits' and keyframes the
/// navigation version.
/// </summary>
public sealed partial class Match
{
    private readonly List<DepositState> _deposits = new();
    private readonly Dictionary<EntityId, DepositState> _depositsById = new();
    private readonly SideStockpiles _stockpiles;
    private long _tick;
    private int _nextEntityId = 1;

    public Match(MatchStartSettings settings, MatchDefinitions definitions, IPathfinder pathfinder)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(pathfinder);
        Settings = settings;
        Definitions = definitions;
        Pathfinder = pathfinder;
        Random = new MatchRandom(settings.MapSeed);
        _stockpiles = new SideStockpiles(
            MatchFormats.Sides(settings.Format),
            settings.StartingStockpile ?? GoodAmounts.From(definitions.Rules.StartingStockpile));
        if (settings.Map != null)
        {
            // HQs first, in Seat order, so their ids are 1 to the Side count.
            SpawnHqs(settings.Map);
            SpawnDeposits(settings.Map);
        }

        Fog = new FogOfWar(this);
        Fog.DiscoverKnownEnemyHqs();
    }

    public MatchStartSettings Settings { get; }
    public MatchDefinitions Definitions { get; }

    /// <summary>The match's pathfinder over the Map.</summary>
    public IPathfinder Pathfinder { get; }

    /// <summary>The generated Map the match is played on, if it has one.</summary>
    public GeneratedMap? Map => Settings.Map;

    /// <summary>The match's Fog of war: each Team's sight and memory, and the sight rules.</summary>
    public FogOfWar Fog { get; }

    /// <summary>The match's only source of gameplay randomness.</summary>
    public MatchRandom Random { get; }

    /// <summary>How many ticks the match has run.</summary>
    public long Tick => _tick;

    /// <summary>The id the next new entity gets; part of every keyframe, so restoring rewinds it too.</summary>
    public EntityId NextEntityId => new(_nextEntityId);

    /// <summary>
    /// Goes up by one at every <see cref="RestoreKeyframe"/>. Views keep the epoch they drew and fully
    /// resync when it moves. Not match state: neither keyframed nor hashed.
    /// </summary>
    public int ViewEpoch { get; private set; }

    /// <summary>The only door to every Side's Goods: charges, deposits and what is available.</summary>
    public ILogistics Goods => _stockpiles;

    /// <summary>
    /// Sets <paramref name="side"/>'s Goods outright. Only for a LAN Guest applying the Host's snapshot
    /// and for staging tests; goes away when the Guest runs the simulation itself (#24).
    /// </summary>
    public void OverwriteGoods(SideId side, GoodAmounts amounts) => _stockpiles.Overwrite(side, amounts);

    /// <summary>Every Deposit, depleted ones included, in entity-id order.</summary>
    public IReadOnlyList<DepositState> Deposits => _deposits;

    public bool TryGetDeposit(EntityId id, out DepositState deposit)
    {
        return _depositsById.TryGetValue(id, out deposit!);
    }

    public DepositState GetDeposit(EntityId id)
    {
        return _depositsById.TryGetValue(id, out DepositState? deposit)
            ? deposit
            : throw new KeyNotFoundException($"The match has no Deposit {id}.");
    }

    /// <summary>Adds a Deposit of <paramref name="good"/> holding <paramref name="yield"/>.</summary>
    public EntityId AddDeposit(RawResourceType good, Vector3 position, int yield)
    {
        return CreateDeposit(good, position, yield).Id;
    }

    /// <summary>Takes up to <paramref name="amount"/> Yield out of Deposit <paramref name="id"/>; returns how much came out.</summary>
    public int ExtractFromDeposit(EntityId id, int amount)
    {
        return GetDeposit(id).Extract(amount);
    }

    /// <summary>Runs one fixed tick.</summary>
    public TickResult AdvanceTick()
    {
        long tick = _tick;
        _tick++;
        for (int i = _tickEventsReported; i < _tickEvents.Count; i++)
        {
            _eventsTaken.Add(_tickEvents[i]);
        }

        // The events still gathered stay readable until the next Side phase, but are reported only once.
        _tickEventsReported = _tickEvents.Count;
        TickResult result = new(tick, [.. _appliedOrders], [.. _orderOutcomes], [.. _eventsTaken]);
        _appliedOrders.Clear();
        _orderOutcomes.Clear();
        _eventsTaken.Clear();
        return result;
    }

    /// <summary>A hash of the whole match state (ADR 0009), from the same walk as <see cref="CaptureKeyframe"/>.</summary>
    public ulong ComputeStateHash()
    {
        HashingWalker hasher = new();
        Walk(hasher);
        return hasher.Value;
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
        ViewEpoch++;
    }

    /// <summary>
    /// The one walk over the match state. Order: tick, RNG, next entity id, the navigation version, every Side's Goods (Sides
    /// in Seat order, Goods in <see cref="GoodType"/> order), the Deposits in entity-id order, then
    /// the starting HQs (Seat order), the buildings in entity-id order and the Robots in entity-id
    /// order (place, HP, movement and path, Order queue, Worker Order and cargo), then each Side's
    /// reserved Robot cap slots (Seat order), then each Team's Fog of war in Team order (cells as runs,
    /// found Deposits, last-seen Yields, found enemy buildings, timed reveals; all in entity-id order),
    /// and last the <see cref="Victory.MatchOutcome"/>. Each building carries its factory production.
    /// </summary>
    private void Walk(IStateWalker walker)
    {
        walker.Walk(ref _tick);
        ulong random = Random.State;
        walker.Walk(ref random);
        walker.Walk(ref _nextEntityId);
        int navigationVersion = Pathfinder.NavigationVersion;
        walker.Walk(ref navigationVersion);
        _stockpiles.Walk(walker);

        int depositCount = _deposits.Count;
        walker.Walk(ref depositCount);
        if (walker.IsReading)
        {
            _deposits.Clear();
            _depositsById.Clear();
            for (int i = 0; i < depositCount; i++)
            {
                DepositState deposit = new();
                deposit.Walk(walker);
                _deposits.Add(deposit);
                _depositsById.Add(deposit.Id, deposit);
            }

            Random.Restore(random);
            WalkBuildings(walker, navigationVersion);
            WalkRobots(walker);
            WalkProduction(walker);
            Fog.Walk(walker);
            WalkOutcome(walker);
            return;
        }

        foreach (DepositState deposit in _deposits)
        {
            deposit.Walk(walker);
        }

        WalkBuildings(walker, navigationVersion);
        WalkRobots(walker);
        WalkProduction(walker);
        Fog.Walk(walker);
        WalkOutcome(walker);
    }

    private void SpawnDeposits(GeneratedMap map)
    {
        foreach (GeneratedCluster cluster in map.Clusters)
        {
            int yield = DepositYieldOf(cluster.Type);
            foreach (Vector3 position in cluster.Deposits)
            {
                CreateDeposit(cluster.Type, position, yield);
            }
        }
    }

    private DepositState CreateDeposit(RawResourceType good, Vector3 position, int yield)
    {
        DepositState deposit = new(AllocateId(), good, position, SimMath.Max(1, yield));
        _deposits.Add(deposit);
        _depositsById.Add(deposit.Id, deposit);
        return deposit;
    }

    /// <summary>
    /// Takes the next entity id for an entity the game still makes itself (a LAN Guest's proxies,
    /// until #24), so its NetId never clashes with a match entity's.
    /// </summary>
    public EntityId AllocateEntityId() => AllocateId();

    private EntityId AllocateId() => new(_nextEntityId++);

    /// <summary>One Deposit's Yield of <paramref name="good"/> under the Deposit yield multiplier, rounded down.</summary>
    private int DepositYieldOf(RawResourceType good)
    {
        int authored = Definitions.GetGood(GoodIdOf(good)).DepositYield;
        // Ignores float noise just below a whole number, as the game's Match settings do.
        return (int)SimMath.Floor(authored * (double)Settings.DepositYieldMultiplier + 1e-4);
    }

    private static DefinitionId GoodIdOf(RawResourceType good) => new(good switch
    {
        RawResourceType.Wood => "wood",
        RawResourceType.Ore => "ore",
        RawResourceType.Crystal => "crystal",
        _ => throw new ArgumentOutOfRangeException(nameof(good), good, null),
    });
}
