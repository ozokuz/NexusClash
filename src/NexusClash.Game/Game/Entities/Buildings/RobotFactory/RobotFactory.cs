using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Production;
using NexusClash.Systems.Production;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Entities.Buildings.RobotFactory;

/// <summary>
/// The view of a Robot Factory's Production queue. The match owns the queue
/// (<see cref="RobotFactoryState"/>): one active build at a time, its Robot cap slot and cost taken
/// when it starts, the finished Robot spawned on reachable navmesh next to the factory. Orders here
/// are recorded for Replays and go to the match. A LAN Guest's proxy shows the Host's replicated queue.
/// </summary>
public sealed partial class RobotFactory : Node
{
    private readonly List<RobotType> _waitingQueue = new();

    [Export] private Building? _building;
    private bool _hasActiveBuild;
    private RobotType _activeRobotType;
    private float _buildDuration;
    private float _buildElapsed;
    private RobotProductionBlockReason _blockReason;
    private string _blockMessage = string.Empty;
    private bool _isPaused;

    public event Action<RobotFactory>? ProductionChanged;

    /// <summary>A Robot this factory built joined the match (raised by the match controller).</summary>
    public event Action<RobotFactory, Robot>? RobotSpawned;

    public Building? Building => _building ??= GetParentOrNull<Building>();

    /// <summary>The match's queue of this factory; null while unbound (a LAN Guest's proxy) or once it left the match.</summary>
    public RobotFactoryState? State => Building?.BoundState?.RobotFactory;

    public bool HasActiveBuild => State?.HasActiveBuild ?? _hasActiveBuild;
    public RobotType ActiveRobotType => State is RobotFactoryState state ? (state.HasActiveBuild ? DefinitionIds.RobotTypeOf(state.ActiveRobot) : default) : _activeRobotType;
    public float BuildDuration => State?.Duration ?? _buildDuration;
    public float BuildElapsed => State?.Elapsed ?? _buildElapsed;
    public float BuildProgress => !HasActiveBuild || BuildDuration <= 0f ? 0f : Mathf.Clamp(BuildElapsed / BuildDuration, 0f, 1f);
    public float RemainingSeconds => HasActiveBuild ? Mathf.Max(0f, BuildDuration - BuildElapsed) : 0f;

    public IReadOnlyList<RobotType> WaitingQueue
    {
        get
        {
            if (State is RobotFactoryState state)
            {
                _waitingQueue.Clear();
                foreach (DefinitionId robot in state.Waiting)
                {
                    _waitingQueue.Add(DefinitionIds.RobotTypeOf(robot));
                }
            }

            return _waitingQueue;
        }
    }

    public int WaitingCount => State?.Waiting.Count ?? _waitingQueue.Count;
    public RobotProductionBlockReason BlockReason => State is RobotFactoryState state ? ProductionStatusText.ReasonOf(state.Block) : _blockReason;

    public string BlockMessage
    {
        get
        {
            if (State is not RobotFactoryState state)
            {
                return _blockMessage;
            }

            var match = MatchController.FindFor(this);
            SideState? side = match != null && Building != null ? match.GetSide(Building.Side) : null;
            return ProductionStatusText.Format(state.Block, state.Missing, side?.UsedRobotCap ?? 0, match?.MaxRobotsPerSide ?? 0);
        }
    }

    /// <summary>
    /// A paused Robot Factory holds its Production queue: the active build stops
    /// advancing and no waiting entry starts. Nothing is refunded.
    /// </summary>
    public bool IsPaused => State?.IsPaused ?? _isPaused;

    /// <summary>
    /// Why the next queued robot cannot start ("Waiting for 3 Metal", "Robot cap
    /// reached"), worked out live from <paramref name="side"/> (the owner's side) and the Goods it holds.
    /// Null when the factory is not held up: idle, building, paused, or about to start.
    /// </summary>
    public string? GetWaitingReason(SideState? side, GoodAmounts goods, MatchConfig? config)
    {
        IReadOnlyList<RobotType> waiting = WaitingQueue;
        if (IsPaused || HasActiveBuild || waiting.Count == 0 || config == null || side == null)
        {
            return null;
        }

        if (side.UsedRobotCap >= config.MaxRobotsPerSide)
        {
            return "Robot cap reached";
        }

        string missing = GoodCatalog.FormatMissing(config.GetRobotBuildCost(waiting[0]), goods);
        return string.IsNullOrEmpty(missing) ? null : $"Waiting for {missing}";
    }

    /// <summary>Idle / Producing / Waiting / Paused, from the same live state as <see cref="GetWaitingReason"/>.</summary>
    public FactoryStatus GetStatus(SideState? side, GoodAmounts goods, MatchConfig? config)
    {
        if (IsPaused)
        {
            return FactoryStatus.Paused;
        }

        if (HasActiveBuild)
        {
            return FactoryStatus.Producing;
        }

        if (GetWaitingReason(side, goods, config) != null)
        {
            return FactoryStatus.Waiting;
        }

        return WaitingCount > 0 ? FactoryStatus.Producing : FactoryStatus.Idle;
    }

    public void SetPaused(bool paused, MatchController? match = null)
    {
        if (IsPaused == paused || !TryGetBound(match, out MatchController controller, out SimulationMatch simulation, out Building owner))
        {
            return;
        }

        controller.RecordOrder(MatchOrder.ForBuilding(MatchOrderKind.PauseRobotFactory, owner, paused ? 1 : 0));
        simulation.SetFactoryPaused(owner.Id, paused);
        controller.NotifyRobotCapChanges();
        ProductionChanged?.Invoke(this);
    }

    /// <summary>Flips the paused state and returns the new value.</summary>
    public bool TogglePaused(MatchController? match = null)
    {
        SetPaused(!IsPaused, match);
        return IsPaused;
    }

    internal void BindToBuilding(Building? owner)
    {
        _building = owner;
    }

    public override void _Ready()
    {
        BindToBuilding(_building ?? GetParentOrNull<Building>());
    }

    /// <summary>Shows the Host's queue on a LAN Guest's proxy.</summary>
    internal void ApplyReplicatedState(
        bool paused,
        bool activeBuild,
        RobotType activeType,
        float duration,
        float elapsed,
        RobotProductionBlockReason reason,
        string message,
        IReadOnlyList<RobotType> waiting)
    {
        _isPaused = paused;
        _hasActiveBuild = activeBuild;
        _activeRobotType = activeType;
        _buildDuration = duration;
        _buildElapsed = elapsed;
        _blockReason = reason;
        _blockMessage = message ?? string.Empty;

        _waitingQueue.Clear();
        if (waiting != null)
        {
            for (int i = 0; i < waiting.Count; i++)
            {
                _waitingQueue.Add(waiting[i]);
            }
        }

        ProductionChanged?.Invoke(this);
    }

    public bool EnqueueRobot(RobotType type, MatchController? match = null)
    {
        if (Building is not { IsAlive: true } || !TryGetBound(match, out MatchController controller, out SimulationMatch simulation, out Building owner))
        {
            return false;
        }

        controller.RecordOrder(MatchOrder.ForBuilding(MatchOrderKind.EnqueueRobot, owner, (int)type));
        bool queued = simulation.EnqueueRobot(owner.Id, DefinitionIds.Of(type));
        controller.NotifyRobotCapChanges();
        ProductionChanged?.Invoke(this);
        return queued;
    }

    public bool RemoveWaitingEntry(int waitingIndex, MatchController? match = null)
    {
        if (waitingIndex < 0 || waitingIndex >= WaitingCount
            || !TryGetBound(match, out MatchController controller, out SimulationMatch simulation, out Building owner))
        {
            return false;
        }

        controller.RecordOrder(MatchOrder.ForBuilding(MatchOrderKind.CancelWaitingRobot, owner, waitingIndex));
        bool removed = simulation.RemoveWaiting(owner.Id, waitingIndex);
        controller.NotifyRobotCapChanges();
        ProductionChanged?.Invoke(this);
        return removed;
    }

    /// <summary>Runs one production step of <paramref name="deltaTime"/> through the match: staging and tests. The tick runs production itself.</summary>
    public void TickProduction(float deltaTime, MatchController? match = null)
    {
        if (TryGetBound(match, out MatchController controller, out SimulationMatch simulation, out Building owner) && !controller.HasMatchEnded)
        {
            simulation.TickProduction(owner.Id, deltaTime);
            controller.NotifyRobotCapChanges();
        }
    }

    /// <summary>Raised by the match controller once the Robot this factory finished has its view.</summary>
    internal void NotifyRobotSpawned(Robot robot)
    {
        RobotSpawned?.Invoke(this, robot);
        ProductionChanged?.Invoke(this);
    }

    /// <summary>Where a Robot made here would spawn now, on reachable navmesh next to the factory.</summary>
    public bool TryFindReachableSpawnPoint(MatchController? controller, out Vector3 spawnPos, out float spawnYaw)
    {
        return TryFindSpawnPoint(Building, allowFallback: true, out spawnPos, out spawnYaw);
    }

    internal static bool TryFindHqSpawnPoint(MatchController? controller, Building? hq, out Vector3 spawnPos, out float spawnYaw)
    {
        return TryFindSpawnPoint(hq, allowFallback: false, out spawnPos, out spawnYaw);
    }

    private static bool TryFindSpawnPoint(Building? building, bool allowFallback, out Vector3 spawnPos, out float spawnYaw)
    {
        spawnPos = Vector3.Zero;
        spawnYaw = 0f;
        if (building?.Simulation is not SimulationMatch simulation
            || !simulation.TryFindSpawnPoint(building.Id, allowFallback, out System.Numerics.Vector3 position, out spawnYaw))
        {
            return false;
        }

        spawnPos = position.ToGodot();
        return true;
    }

    private bool TryGetBound(MatchController? match, out MatchController controller, out SimulationMatch simulation, out Building owner)
    {
        controller = match ?? MatchController.FindFor(this)!;
        simulation = null!;
        owner = Building!;
        if (controller == null || owner == null || owner.Simulation is not SimulationMatch bound)
        {
            return false;
        }

        simulation = bound;
        return true;
    }
}
