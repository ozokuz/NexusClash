using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// One match's simulation (ADR 0011), built from Match settings, definition records and a
/// pathfinder. It advances one fixed tick at a time and owns the match RNG, the entity ids and the
/// entities moved in so far (Deposits). Keyframes and the state hash come from one walk over that state.
/// </summary>
public sealed class Match
{
    private readonly List<DepositState> _deposits = new();
    private readonly Dictionary<EntityId, DepositState> _depositsById = new();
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
        if (settings.Map != null)
        {
            SpawnDeposits(settings.Map);
        }
    }

    public MatchStartSettings Settings { get; }
    public MatchDefinitions Definitions { get; }

    /// <summary>The navmesh the match's Deposits (and later buildings) carve, in entity-id order.</summary>
    public IPathfinder Pathfinder { get; }

    /// <summary>The generated Map the match is played on, if it has one.</summary>
    public GeneratedMap? Map => Settings.Map;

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

    /// <summary>Adds a Deposit of <paramref name="good"/> holding <paramref name="yield"/>, carving the navmesh at once.</summary>
    public EntityId AddDeposit(RawResourceType good, Vector3 position, int yield)
    {
        DepositState deposit = CreateDeposit(good, position, yield);
        Pathfinder.ApplyChanges();
        return deposit.Id;
    }

    /// <summary>
    /// Takes up to <paramref name="amount"/> Yield out of Deposit <paramref name="id"/>; returns how
    /// much came out. A Deposit that runs dry stops carving the navmesh at once.
    /// </summary>
    public int ExtractFromDeposit(EntityId id, int amount)
    {
        DepositState deposit = GetDeposit(id);
        int extracted = deposit.Extract(amount);
        if (extracted > 0 && deposit.IsDepleted && Pathfinder.RemoveObstacle(id.Value))
        {
            Pathfinder.ApplyChanges();
        }

        return extracted;
    }

    /// <summary>Runs one fixed tick.</summary>
    public TickResult AdvanceTick()
    {
        long tick = _tick;
        _tick++;
        return new TickResult(tick);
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

    /// <summary>
    /// Puts the match back to <paramref name="keyframe"/>, earlier or later than now, rebuilding the
    /// navmesh from the restored obstacles, and bumps <see cref="ViewEpoch"/>.
    /// </summary>
    public void RestoreKeyframe(SimulationKeyframe keyframe)
    {
        ArgumentNullException.ThrowIfNull(keyframe);
        KeyframeReader reader = new(keyframe.CopyState());
        Walk(reader);
        reader.EnsureFinished();
        ViewEpoch++;
    }

    /// <summary>
    /// The one walk over the match state. Order: tick, RNG, next entity id, navigation version,
    /// then the Deposits in entity-id order.
    /// </summary>
    private void Walk(IStateWalker walker)
    {
        walker.Walk(ref _tick);
        ulong random = Random.State;
        walker.Walk(ref random);
        walker.Walk(ref _nextEntityId);
        int navigationVersion = Pathfinder.NavigationVersion;
        walker.Walk(ref navigationVersion);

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
            Pathfinder.Restore(CollectObstacles(), navigationVersion);
            return;
        }

        foreach (DepositState deposit in _deposits)
        {
            deposit.Walk(walker);
        }
    }

    /// <summary>Every navmesh obstacle the match state implies: one per Deposit that isn't depleted.</summary>
    private List<KeyValuePair<int, NavObstacle>> CollectObstacles()
    {
        List<KeyValuePair<int, NavObstacle>> obstacles = new();
        foreach (DepositState deposit in _deposits)
        {
            if (!deposit.IsDepleted)
            {
                obstacles.Add(new KeyValuePair<int, NavObstacle>(deposit.Id.Value, ObstacleOf(deposit)));
            }
        }

        return obstacles;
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

        Pathfinder.ApplyChanges();
    }

    private DepositState CreateDeposit(RawResourceType good, Vector3 position, int yield)
    {
        DepositState deposit = new(AllocateId(), good, position, SimMath.Max(1, yield));
        _deposits.Add(deposit);
        _depositsById.Add(deposit.Id, deposit);
        Pathfinder.SetObstacle(deposit.Id.Value, ObstacleOf(deposit));
        return deposit;
    }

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

    private static NavObstacle ObstacleOf(DepositState deposit) => new(deposit.Position, DepositState.Footprint);
}
