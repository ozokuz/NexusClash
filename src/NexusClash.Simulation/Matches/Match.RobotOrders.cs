using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Robot Orders: moves (one Robot straight to the point, a group spread over distinct reachable
/// slots), Stop, and the Order queue a Robot works through once its current Order is done.
/// </summary>
public sealed partial class Match
{
    /// <summary>
    /// Moves <paramref name="robots"/> to <paramref name="point"/>: one Robot straight there, a group
    /// over distinct reachable slots <paramref name="spacing"/> apart (the rules' spacing when not
    /// positive). Each Robot that takes it drops its current Order and queue.
    /// </summary>
    public GroupMoveOutcome Move(IReadOnlyList<EntityId> robots, Vector3 point, float spacing = -1f, float stoppingDistance = 0.5f)
    {
        IReadOnlyList<MoveSlot?> slots = PlanMove(robots, point, spacing);
        List<EntityId> accepted = new();
        List<Vector3> destinations = new();
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] is MoveSlot slot)
            {
                StartMove(robots[i], slot.Destination, slot.Path, stoppingDistance);
                accepted.Add(robots[i]);
                destinations.Add(slot.Destination);
            }
        }

        return new GroupMoveOutcome(accepted, destinations, slots.Count - accepted.Count);
    }

    /// <summary>
    /// Where each of <paramref name="robots"/> would go for a move to <paramref name="point"/>: one
    /// Robot straight there, a group spread over distinct reachable slots; null for a Robot that
    /// can't get there. Changes nothing.
    /// </summary>
    public IReadOnlyList<MoveSlot?> PlanMove(IReadOnlyList<EntityId> robots, Vector3 point, float spacing = -1f)
    {
        var slots = new MoveSlot?[robots.Count];
        if (robots.Count == 0)
        {
            return slots;
        }

        if (robots.Count == 1)
        {
            if (TryValidateDestination(robots[0], point, out Vector3 sampled, out Vector3[]? path))
            {
                slots[0] = new MoveSlot(sampled, path!);
            }

            return slots;
        }

        if (!_robotsById.TryGetValue(robots[0], out RobotState? first)
            || !TrySampleNavMesh(point, first.Mover.SampleRadius, out Vector3 anchor))
        {
            return slots;
        }

        List<Vector3> offsets = GroupCandidateOffsets(robots.Count, ResolveGroupSpacing(spacing));
        List<Vector3> claimed = new(robots.Count);
        for (int i = 0; i < robots.Count; i++)
        {
            if (TryFindDistinctReachableSlot(robots[i], anchor, offsets, claimed, out Vector3 destination, out Vector3[]? path))
            {
                slots[i] = new MoveSlot(destination, path!);
                claimed.Add(destination);
            }
        }

        return slots;
    }

    /// <summary>
    /// The spot each of <paramref name="robots"/> takes for a queued move to <paramref name="point"/>,
    /// as a group move would spread them; the navmesh point (or <paramref name="point"/>) for a Robot with no slot.
    /// </summary>
    public Vector3[] QueuedMoveSlots(IReadOnlyList<EntityId> robots, Vector3 point, float spacing = -1f)
    {
        var slots = new Vector3[robots.Count];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = point;
        }

        if (robots.Count <= 1 || !_robotsById.TryGetValue(robots[0], out RobotState? first)
            || !TrySampleNavMesh(point, first.Mover.SampleRadius, out Vector3 anchor))
        {
            return slots;
        }

        List<Vector3> offsets = GroupCandidateOffsets(robots.Count, ResolveGroupSpacing(spacing));
        List<Vector3> claimed = new(robots.Count);
        for (int i = 0; i < robots.Count; i++)
        {
            if (TryFindDistinctReachableSlot(robots[i], anchor, offsets, claimed, out Vector3 slot, out _))
            {
                claimed.Add(slot);
                slots[i] = slot;
            }
            else
            {
                slots[i] = anchor;
            }
        }

        return slots;
    }

    /// <summary>Sends Robot <paramref name="robot"/> along a validated path, replacing its Order and queue (a Move).</summary>
    public void StartMove(EntityId robot, Vector3 destination, Vector3[]? path, float stoppingDistance = 0.5f)
    {
        if (!_robotsById.TryGetValue(robot, out RobotState? state))
        {
            return;
        }

        state.Queue.Clear();
        if (state.Worker != null)
        {
            ClearWorkerOrder(state);
        }

        if (state.Combat != null)
        {
            CancelCombatOrders(state.Combat);
        }
        state.Mover.TryMoveToValidated(this, destination, path, stoppingDistance);
    }

    /// <summary>Moves Robot <paramref name="robot"/> along a validated path without touching its Order (its Order's own walking).</summary>
    public bool MoveAlong(EntityId robot, Vector3 destination, Vector3[]? path, float stoppingDistance = 0.5f)
    {
        return _robotsById.TryGetValue(robot, out RobotState? state)
            && state.Mover.TryMoveToValidated(this, destination, path, stoppingDistance);
    }

    /// <summary>Moves Robot <paramref name="robot"/> towards <paramref name="point"/> without touching its Order; false when it can't get there.</summary>
    public bool MoveTowards(EntityId robot, Vector3 point, float stoppingDistance = 0.5f, float maxSampleDistance = -1f)
    {
        return _robotsById.TryGetValue(robot, out RobotState? state)
            && state.Mover.TryMoveTo(this, point, stoppingDistance, maxSampleDistance);
    }

    /// <summary>Stops Robot <paramref name="robot"/> where it stands; its Order stays.</summary>
    public void StopMoving(EntityId robot)
    {
        if (_robotsById.TryGetValue(robot, out RobotState? state))
        {
            state.Mover.Stop(this);
        }
    }

    /// <summary>
    /// Turns Robot <paramref name="robot"/>'s navigation off (it stops, finds no path and takes no
    /// moves) or back on; a dead Robot's stays off.
    /// </summary>
    public void SetNavigationEnabled(EntityId robot, bool enabled)
    {
        if (!_robotsById.TryGetValue(robot, out RobotState? state))
        {
            return;
        }

        if (!enabled)
        {
            state.Mover.Disable(this);
        }
        else if (state.IsAlive)
        {
            state.Mover.Enable();
        }
    }

    /// <summary>True when the last Order Robot <paramref name="robot"/> will carry out never ends by itself (Assign to Station).</summary>
    public bool EndsWithLoopingOrder(EntityId robot)
    {
        if (!_robotsById.TryGetValue(robot, out RobotState? state))
        {
            return false;
        }

        QueuedOrder? last = state.Queue.Last;
        return last != null ? last.Value.IsLooping : state.Worker != null && state.Worker.IsOnLoopingOrder;
    }

    /// <summary>Whether Robot <paramref name="robot"/> can take a queued Order of <paramref name="kind"/>, and why not.</summary>
    public QueueRejection CanQueue(EntityId robot, RobotOrderKind kind)
    {
        if (!_robotsById.TryGetValue(robot, out RobotState? state))
        {
            return QueueRejection.NotQueueable;
        }

        return kind switch
        {
            RobotOrderKind.Move or RobotOrderKind.AttackMove or RobotOrderKind.Attack => QueueRejection.None,
            RobotOrderKind.AssignWorker or RobotOrderKind.Build or RobotOrderKind.DeliverCargo
                => state.IsWorker ? QueueRejection.None : QueueRejection.WorkersOnly,
            RobotOrderKind.Rearm => state.IsWorker ? QueueRejection.CombatRobotsOnly : QueueRejection.None,
            _ => QueueRejection.NotQueueable,
        };
    }

    /// <summary>
    /// Appends <paramref name="order"/> to Robot <paramref name="robot"/>'s queue. The caller starts
    /// it at once instead when the Robot has no current Order and an empty queue (<see cref="StartQueuedOrder"/>).
    /// </summary>
    public QueueRejection Enqueue(EntityId robot, QueuedOrder order)
    {
        if (!_robotsById.TryGetValue(robot, out RobotState? state) || !state.IsAlive)
        {
            return QueueRejection.NotQueueable;
        }

        if (EndsWithLoopingOrder(robot))
        {
            return QueueRejection.AfterLoopingOrder;
        }

        QueueRejection rejection = CanQueue(robot, order.Kind);
        if (rejection == QueueRejection.None)
        {
            state.Queue.Append(order);
        }

        return rejection;
    }

    /// <summary>
    /// Starts <paramref name="order"/> for Robot <paramref name="robot"/> as its current Order, keeping
    /// its queue; false when the Order no longer applies (its target is gone or out of reach).
    /// </summary>
    public bool StartQueuedOrder(EntityId robot, QueuedOrder order)
    {
        if (!_robotsById.TryGetValue(robot, out RobotState? state) || !state.IsAlive)
        {
            return false;
        }

        QueuedOrder[] rest = state.Queue.TakeAll();
        bool started = RunQueuedOrder(state, order);
        state.Queue.Restore(rest);
        return started;
    }

    /// <summary>Takes queued Orders off the queue and starts them until one is under way or the queue is empty.</summary>
    private void TickOrderQueue(RobotState robot)
    {
        while (robot.IsAlive && !HasCurrentOrder(robot) && robot.Queue.TryTakeNext(out QueuedOrder next))
        {
            // The Order paths clear a Robot's queue when they take a new Order; keep the rest of it.
            QueuedOrder[] rest = robot.Queue.TakeAll();
            RunQueuedOrder(robot, next);
            robot.Queue.Restore(rest);
        }
    }

    private bool RunQueuedOrder(RobotState robot, QueuedOrder order)
    {
        EntityId id = robot.Id;
        switch (order.Kind)
        {
            case RobotOrderKind.Move:
                if (TryValidateDestination(id, order.Point, out Vector3 sampled, out Vector3[]? path))
                {
                    StartMove(id, sampled, path, order.StoppingDistance);
                    return true;
                }

                return false;
            case RobotOrderKind.AssignWorker:
                return AssignWorker(id, order.Target) == WorkerOrderRejection.None;
            case RobotOrderKind.Build:
                return Build(id, order.Target) == WorkerOrderRejection.None;
            case RobotOrderKind.DeliverCargo:
                return DeliverCargo(id, order.Target) == WorkerOrderRejection.None;
            case RobotOrderKind.Attack when robot.IsWorker:
                return WorkerAttack(id, order.Target) == WorkerOrderRejection.None;
            case RobotOrderKind.Attack:
                return Attack(id, order.Target) == CombatOrderRejection.None;
            case RobotOrderKind.Rearm:
                return Rearm(id, order.Target) == CombatOrderRejection.None;
            case RobotOrderKind.AttackMove:
                if (TryValidateDestination(id, order.Point, out Vector3 attackPoint, out Vector3[]? attackPath))
                {
                    StartAttackMove(id, attackPoint, attackPath, order.StoppingDistance);
                    return true;
                }

                return false;
            default:
                return false;
        }
    }
}

/// <summary>Where a move sends one Robot: the navmesh point and the path to it.</summary>
public readonly record struct MoveSlot(Vector3 Destination, Vector3[] Path);

/// <summary>What a group move did: the Robots that took it and where each goes, and how many could not get there.</summary>
public sealed record GroupMoveOutcome(IReadOnlyList<EntityId> Accepted, IReadOnlyList<Vector3> Destinations, int Rejected);

/// <summary>Why a Robot refused to queue an Order.</summary>
public enum QueueRejection
{
    None = 0,
    NotQueueable,

    /// <summary>Its last Order (Assign to Station) never ends, so nothing can follow it.</summary>
    AfterLoopingOrder,
    WorkersOnly,
    CombatRobotsOnly,
}
