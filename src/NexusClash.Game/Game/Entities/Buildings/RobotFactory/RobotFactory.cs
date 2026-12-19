using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Orders;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Production;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Entities.Buildings.RobotFactory;

/// <summary>
/// The view of a Robot Factory's Production queue. The match owns the queue: one active build at
/// a time, its Robot cap slot and cost taken when it starts, the finished Robot spawned on
/// reachable navmesh next to the factory. This node reads it from the local viewer's match view
/// (<see cref="FactoryView"/>) on a Host, a Guest and in a Replay alike; its orders are recorded
/// for Replays and go to the match.
/// </summary>
public sealed partial class RobotFactory : Node
{
    private readonly List<RobotType> _waitingQueue = new();

    [Export] private Building? _building;

    public event Action<RobotFactory>? ProductionChanged;

    /// <summary>Raises <see cref="ProductionChanged"/> after an order or a new match view changed this factory.</summary>
    internal void NotifyProductionChanged() => ProductionChanged?.Invoke(this);

    /// <summary>A Robot this factory built joined the match (raised by the match controller).</summary>
    public event Action<RobotFactory, Robot>? RobotSpawned;

    public Building? Building => _building ??= GetParentOrNull<Building>();

    /// <summary>The factory's queue as the match view shows it; null outside a match or to another Team.</summary>
    public FactoryView? Shown => Building?.ShownDetail?.RobotFactory;

    public bool HasActiveBuild => Shown?.Active.HasValue ?? false;
    public RobotType ActiveRobotType => Shown?.Active is DefinitionId active ? DefinitionIds.RobotTypeOf(active) : default;
    public float BuildDuration => Shown is FactoryView view ? ProductionStatusText.Timing(view.Progress, view.RemainingSeconds).Duration : 0f;
    public float BuildElapsed => Shown is FactoryView view ? ProductionStatusText.Timing(view.Progress, view.RemainingSeconds).Elapsed : 0f;
    public float BuildProgress => HasActiveBuild ? Mathf.Clamp(Shown!.Progress, 0f, 1f) : 0f;
    public float RemainingSeconds => HasActiveBuild ? Mathf.Max(0f, Shown!.RemainingSeconds) : 0f;

    public IReadOnlyList<RobotType> WaitingQueue
    {
        get
        {
            _waitingQueue.Clear();
            if (Shown is FactoryView view)
            {
                foreach (DefinitionId robot in view.Waiting)
                {
                    _waitingQueue.Add(DefinitionIds.RobotTypeOf(robot));
                }
            }

            return _waitingQueue;
        }
    }

    public int WaitingCount => Shown?.Waiting.Count ?? 0;
    public RobotProductionBlockReason BlockReason => Shown is FactoryView view ? ProductionStatusText.ReasonOf(view.Block) : default;

    /// <summary>
    /// A paused Robot Factory holds its Production queue: the active build stops
    /// advancing and no waiting entry starts. Nothing is refunded.
    /// </summary>
    public bool IsPaused => Shown?.IsPaused ?? false;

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
        if (IsPaused == paused || !TryGetBound(match, out MatchController controller, out Building owner))
        {
            return;
        }

        controller.Submit(MatchOrders.ForBuilding(MatchOrderKind.PauseRobotFactory, owner, paused ? 1 : 0));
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

    public bool EnqueueRobot(RobotType type, MatchController? match = null) =>
        SubmitOrder(owner => MatchOrders.EnqueueRobot(owner, type), match);

    public bool RemoveWaitingEntry(int waitingIndex, MatchController? match = null) =>
        SubmitOrder(owner => MatchOrders.ForBuilding(MatchOrderKind.CancelWaitingRobot, owner, waitingIndex), match);

    private bool SubmitOrder(System.Func<Building, MatchOrder> build, MatchController? match)
    {
        if (!TryGetBound(match, out MatchController controller, out Building owner))
        {
            return false;
        }

        controller.Submit(build(owner), outcome =>
            controller.ReportRefusal(OrderRejectionText.Format(outcome, owner)));
        return true;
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

    /// <summary>The match and building this factory's orders go to: on a LAN Guest too, which sends them to the Host.</summary>
    private bool TryGetBound(MatchController? match, out MatchController controller, out Building owner)
    {
        controller = match ?? MatchController.FindFor(this)!;
        owner = Building!;
        return controller != null && owner != null && !owner.Id.IsNone;
    }
}
