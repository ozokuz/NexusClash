using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;

namespace NexusClash.Systems.Orders;

/// <summary>
/// The Order queue: an order given with Shift joins each Robot's queue, and a Robot whose current
/// Order is done takes the next one off its queue through the same order paths, unrecorded.
/// </summary>
public static partial class RobotCommandService
{
    public const string QueueAfterLoopingOrderRefusal = "Nothing can follow Assign to Station";

    /// <summary>
    /// Appends an Order of <paramref name="kind"/> to each of <paramref name="robots"/>' Order queues;
    /// a Robot with no current Order and an empty queue starts it at once. Recorded as one queued order.
    /// </summary>
    public static QueueOrderResult EnqueueOrder(
        IReadOnlyList<Robot>? robots,
        MatchOrderKind kind,
        SideEntity? target,
        Vector3 point,
        MatchController? match = null,
        float spacing = -1f,
        float stoppingDistance = 0.5f)
    {
        if (robots == null || robots.Count == 0)
        {
            return new QueueOrderResult(0, 0, "No Robots selected");
        }

        MatchController? controller = match ?? MatchController.FindFor(robots[0]);
        if (controller != null && controller.HasMatchEnded)
        {
            return new QueueOrderResult(0, robots.Count, "Match has ended");
        }

        controller?.RecordOrder(QueuedMatchOrder(kind, robots, target, point, spacing, stoppingDistance));

        List<Robot> validRobots = new(robots.Count);
        foreach (Robot robot in robots)
        {
            if (robot != null && GodotObject.IsInstanceValid(robot) && robot.IsAlive && robot.Mover != null && !validRobots.Contains(robot))
            {
                validRobots.Add(robot);
            }
        }

        if (validRobots.Count == 0)
        {
            return new QueueOrderResult(0, 0, "No valid Robots selected");
        }

        Vector3[] points = kind is MatchOrderKind.Move or MatchOrderKind.AttackMove
            ? QueuedMoveSlots(validRobots, point, spacing, controller)
            : FilledWith(point, validRobots.Count);

        int accepted = 0;
        int rejected = 0;
        string lastFailure = string.Empty;
        for (int i = 0; i < validRobots.Count; i++)
        {
            Robot robot = validRobots[i];
            QueuedOrder entry = new(kind, points[i], target, stoppingDistance);
            string reason;
            bool robotAccepted;
            if (robot.EndsWithLoopingOrder)
            {
                reason = QueueAfterLoopingOrderRefusal;
                robotAccepted = false;
            }
            else if (!QueueableOrders.CanTake(robot.Type, kind, out reason))
            {
                robotAccepted = false;
            }
            else if (!robot.HasCurrentOrder && robot.OrderQueue.Count == 0)
            {
                robotAccepted = RunQueuedOrder(robot, entry, controller, out reason);
            }
            else
            {
                robot.OrderQueue.Append(entry);
                robotAccepted = true;
            }

            if (robotAccepted)
            {
                accepted++;
            }
            else
            {
                rejected++;
                if (!string.IsNullOrEmpty(reason))
                {
                    lastFailure = reason;
                }
            }
        }

        string failure = rejected > 0 ? (string.IsNullOrEmpty(lastFailure) ? "Cannot queue order" : lastFailure) : string.Empty;
        return new QueueOrderResult(accepted, rejected, failure);
    }

    /// <summary>
    /// Takes queued Orders off <paramref name="robot"/>'s queue and starts them, until one is under way
    /// or the queue is empty; a queued Order that no longer applies (its target is gone) is skipped.
    /// </summary>
    public static void StartNextQueuedOrder(Robot robot, MatchController? match)
    {
        while (!robot.HasCurrentOrder && robot.OrderQueue.TryTakeNext(out QueuedOrder entry))
        {
            // The order paths clear a Robot's queue when they take a new Order; keep the rest of it.
            QueuedOrder[] rest = robot.OrderQueue.TakeAll();
            RunQueuedOrder(robot, entry, match, out _);
            robot.OrderQueue.Restore(rest);
        }
    }

    /// <summary>A plain order a Robot takes replaces its current Order and clears its Order queue.</summary>
    private static void ReplaceOrders(Robot robot) => robot.OrderQueue.Clear();

    private static bool RunQueuedOrder(Robot robot, QueuedOrder entry, MatchController? match, out string reason)
    {
        string failure = string.Empty;
        bool accepted = false;
        void Run()
        {
            Robot[] one = [robot];
            var building = entry.Target as Building;
            switch (entry.Kind)
            {
                case MatchOrderKind.Move:
                    MoveOrderResult move = IssueMoveOrder(one, entry.Point, -1f, entry.StoppingDistance);
                    (accepted, failure) = (move.AnyAccepted, move.FailureReason);
                    break;
                case MatchOrderKind.AttackMove:
                    MoveOrderResult attackMove = IssueAttackMoveOrder(one, entry.Point, -1f, entry.StoppingDistance);
                    (accepted, failure) = (attackMove.AnyAccepted, attackMove.FailureReason);
                    break;
                case MatchOrderKind.AssignWorker when building != null:
                    AssignWorkerOrderResult assign = IssueAssignWorkerOrder(one, building);
                    (accepted, failure) = (assign.AnyAccepted, assign.FailureReason);
                    break;
                case MatchOrderKind.Build when building != null:
                    BuildOrderResult build = IssueBuildOrder(one, building);
                    (accepted, failure) = (build.AnyAccepted, build.FailureReason);
                    break;
                case MatchOrderKind.DeliverCargo when building != null:
                    DeliverCargoOrderResult deliver = IssueDeliverCargoOrder(one, building);
                    (accepted, failure) = (deliver.AnyAccepted, deliver.FailureReason);
                    break;
                case MatchOrderKind.Attack:
                    AttackOrderResult attack = IssueAttackOrder(one, entry.Target, match);
                    (accepted, failure) = (attack.AnyAccepted, attack.FailureReason);
                    break;
                case MatchOrderKind.Rearm:
                    RearmOrderResult rearm = IssueRearmOrder(one, building, match);
                    (accepted, failure) = (rearm.AnyAccepted, rearm.FailureReason);
                    break;
                default:
                    failure = "Invalid target";
                    break;
            }
        }

        if (match != null)
        {
            match.ApplyWithoutRecording(Run);
        }
        else
        {
            Run();
        }

        reason = failure;
        return accepted;
    }

    private static MatchOrder QueuedMatchOrder(
        MatchOrderKind kind, IReadOnlyList<Robot> robots, SideEntity? target, Vector3 point, float spacing, float stoppingDistance) =>
        MatchOrder.ForRobots(kind, robots, target) with
        {
            Point = point,
            Spacing = spacing,
            StoppingDistance = stoppingDistance,
            Value = MatchOrder.QueuedFlag,
        };

    /// <summary>Each Robot's own spot around <paramref name="target"/>, as a plain group move would give them.</summary>
    private static Vector3[] QueuedMoveSlots(List<Robot> robots, Vector3 target, float spacing, MatchController? match)
    {
        Vector3[] slots = FilledWith(target, robots.Count);
        if (robots.Count == 1)
        {
            return slots;
        }

        MoveToTarget firstMover = robots[0].Mover!;
        if (!MoveToTarget.TrySampleNavMesh(firstMover.ResolveNavigationMap(), target, firstMover.GetSampleRadius(), out Vector3 anchor))
        {
            return slots;
        }

        List<Vector3> offsets = OrderNavigationPoints.BuildGroupCandidateOffsets(robots.Count, GroupSpacing.Resolve(spacing, match));
        List<Vector3> claimed = new(robots.Count);
        for (int i = 0; i < robots.Count; i++)
        {
            if (OrderNavigationPoints.TryFindDistinctReachableSlot(robots[i].Mover!, anchor, offsets, claimed, out Vector3 slot, out _))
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

    private static Vector3[] FilledWith(Vector3 point, int count)
    {
        var points = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            points[i] = point;
        }

        return points;
    }
}
