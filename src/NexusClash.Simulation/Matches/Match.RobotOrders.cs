using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Robot Orders: moves (one Robot straight to the point, a group spread over distinct reachable
/// slots), Stop, and the Order queue a Robot works through once its current Order is done.
/// </summary>
public sealed partial class Match
{
    /// <summary>
    /// Where each of <paramref name="robots"/> would go for a move to <paramref name="point"/>: one
    /// Robot straight there, a group spread over distinct reachable slots with each Robot on its own
    /// side, so their paths don't cross; null for a Robot that can't get there. Changes nothing.
    /// </summary>
    private IReadOnlyList<MoveSlot?> PlanMove(IReadOnlyList<EntityId> robots, Vector3 point, float spacing = -1f)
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

        List<Vector3> starts = new(robots.Count);
        foreach (EntityId robot in robots)
        {
            starts.Add(_robotsById.TryGetValue(robot, out RobotState? state) ? state.Position : anchor);
        }

        return SpreadOverSlots(robots, starts, anchor, spacing);
    }

    /// <summary>
    /// The spot each of <paramref name="robots"/> takes for a queued move to <paramref name="point"/>,
    /// as a group move would spread them; the navmesh point (or <paramref name="point"/>) for a Robot with no slot.
    /// </summary>
    private Vector3[] QueuedMoveSlots(IReadOnlyList<EntityId> robots, Vector3 point, float spacing = -1f)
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

        List<Vector3> starts = new(robots.Count);
        foreach (EntityId robot in robots)
        {
            starts.Add(_robotsById.TryGetValue(robot, out RobotState? state) ? QueuedLegStart(state) : anchor);
        }

        MoveSlot?[] spread = SpreadOverSlots(robots, starts, anchor, spacing);
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = spread[i] is MoveSlot slot ? slot.Destination : anchor;
        }

        return slots;
    }

    /// <summary>Where a move queued now would start Robot <paramref name="robot"/> from: where its queued moves, or else its current one, end.</summary>
    private static Vector3 QueuedLegStart(RobotState robot)
    {
        Vector3 start = robot.Mover.IsMoving ? robot.Mover.Destination : robot.Position;
        foreach (QueuedOrder order in robot.Queue.Entries)
        {
            if (order.Kind is RobotOrderKind.Move or RobotOrderKind.AttackMove)
            {
                start = order.Point;
            }
        }

        return start;
    }

    /// <summary>
    /// Spreads <paramref name="robots"/> over distinct reachable slots around <paramref name="anchor"/>,
    /// then gives each Robot the slot on its own side of the group: starting from
    /// <paramref name="starts"/>, two Robots swap slots while that shortens their combined straight-line
    /// walk, so no two Robots' walks cross. Null for a Robot with no reachable slot.
    /// </summary>
    private MoveSlot?[] SpreadOverSlots(IReadOnlyList<EntityId> robots, IReadOnlyList<Vector3> starts, Vector3 anchor, float spacing)
    {
        var slots = new MoveSlot?[robots.Count];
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

        PairSlotsWithRobots(robots, starts, slots);
        return slots;
    }

    /// <summary>
    /// Swaps slots between pairs of Robots while a swap shortens the two straight-line walks together
    /// and each Robot can reach the other's slot. Two crossing walks are always longer than the
    /// swapped pair, so none are left crossing. Pairs are tried in index order, and each swap makes
    /// the total strictly shorter, so the result is the same on every run and the loop ends.
    /// </summary>
    private void PairSlotsWithRobots(IReadOnlyList<EntityId> robots, IReadOnlyList<Vector3> starts, MoveSlot?[] slots)
    {
        const float minimumGain = 1e-3f;
        bool swapped = true;
        for (int pass = 0; swapped && pass < robots.Count * robots.Count; pass++)
        {
            swapped = false;
            for (int a = 0; a < slots.Length; a++)
            {
                for (int b = a + 1; b < slots.Length; b++)
                {
                    if (slots[a] is not MoveSlot slotA || slots[b] is not MoveSlot slotB)
                    {
                        continue;
                    }

                    float now = RobotMover.FlatDistance(starts[a], slotA.Destination) + RobotMover.FlatDistance(starts[b], slotB.Destination);
                    float crossed = RobotMover.FlatDistance(starts[a], slotB.Destination) + RobotMover.FlatDistance(starts[b], slotA.Destination);
                    if (crossed < now - minimumGain
                        && TryValidateDestination(robots[a], slotB.Destination, out Vector3 toA, out Vector3[]? pathA)
                        && TryValidateDestination(robots[b], slotA.Destination, out Vector3 toB, out Vector3[]? pathB))
                    {
                        slots[a] = new MoveSlot(toA, pathA!);
                        slots[b] = new MoveSlot(toB, pathB!);
                        swapped = true;
                    }
                }
            }
        }
    }

    /// <summary>Sends Robot <paramref name="robot"/> along a validated path, replacing its Order and queue (a Move).</summary>
    private void StartMove(EntityId robot, Vector3 destination, Vector3[]? path, float stoppingDistance)
    {
        if (!_robotsById.TryGetValue(robot, out RobotState? state))
        {
            return;
        }

        state.Queue.Clear();
        ClearWork(state);
        if (state.Weapon != null)
        {
            HoldFireForMove(state.Weapon);
        }

        state.Mover.TryMoveToValidated(this, destination, path, stoppingDistance);
    }

    /// <summary>True when the last Order Robot <paramref name="robot"/> will carry out never ends by itself (Assign to Station).</summary>
    internal bool EndsWithLoopingOrder(EntityId robot)
    {
        if (!_robotsById.TryGetValue(robot, out RobotState? state))
        {
            return false;
        }

        QueuedOrder? last = state.Queue.Last;
        return last != null ? last.Value.IsLooping : state.Gathering is { IsOnLoopingOrder: true };
    }

    /// <summary>Whether Robot <paramref name="robot"/> can take a queued Order of <paramref name="kind"/>, and why not.</summary>
    private QueueRejection CanQueue(EntityId robot, RobotOrderKind kind)
    {
        if (!_robotsById.TryGetValue(robot, out RobotState? state))
        {
            return QueueRejection.NotQueueable;
        }

        return kind switch
        {
            RobotOrderKind.Move or RobotOrderKind.AttackMove => QueueRejection.None,
            RobotOrderKind.Attack => state.Weapon != null ? QueueRejection.None : QueueRejection.CannotAttack,
            RobotOrderKind.AssignWorker or RobotOrderKind.DeliverCargo
                => state.Gathering != null ? QueueRejection.None : QueueRejection.CannotGather,
            RobotOrderKind.Build => state.Builder != null ? QueueRejection.None : QueueRejection.CannotBuild,
            RobotOrderKind.Rearm => state.HasMagazine ? QueueRejection.None : QueueRejection.CannotRearm,
            _ => QueueRejection.NotQueueable,
        };
    }

    /// <summary>
    /// Appends <paramref name="order"/> to Robot <paramref name="robot"/>'s queue. The caller starts
    /// it at once instead when the Robot has no current Order and an empty queue (<see cref="StartQueuedOrder"/>).
    /// </summary>
    private QueueRejection Enqueue(EntityId robot, QueuedOrder order)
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
    private bool StartQueuedOrder(EntityId robot, QueuedOrder order)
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

/// <summary>Why a Robot refused to queue an Order.</summary>
public enum QueueRejection
{
    None = 0,
    NotQueueable,

    /// <summary>Its last Order (Assign to Station) never ends, so nothing can follow it.</summary>
    AfterLoopingOrder,

    // The ability the Order needs and the Robot lacks.
    CannotGather,
    CannotBuild,
    CannotAttack,
    CannotRearm,
}
