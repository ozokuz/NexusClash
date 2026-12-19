using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>The checks and application of each order for Robots, plain and queued (Shift).</summary>
public sealed partial class Match
{
    private OrderOutcome SubmitGroupMove(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnRobots(issuer, order, out List<RobotState> robots);
        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Robots.Count);
        }

        List<EntityId> ids = IdsOf(robots);
        IReadOnlyList<MoveSlot?> slots = PlanMove(ids, order.Point, order.Spacing);
        float stoppingDistance = ResolveMoveStoppingDistance(order.StoppingDistance);
        RobotTally tally = new(tag, order.Kind);
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] is not MoveSlot slot)
            {
                tally.Refuse(OrderRejection.DestinationUnreachable);
            }
            else
            {
                if (order.Kind == MatchOrderKind.AttackMove)
                {
                    StartAttackMove(ids[i], slot.Destination, slot.Path, stoppingDistance);
                }
                else
                {
                    StartMove(ids[i], slot.Destination, slot.Path, stoppingDistance);
                }

                tally.Accept();
            }
        }

        return tally.Outcome();
    }

    private OrderOutcome SubmitWorkerOrder(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnRobots(issuer, order, out List<RobotState> robots);
        EntityId target = order.Target;
        if (rejection == OrderRejection.None)
        {
            rejection = ValidateOwnBuildingTarget(issuer, order.Kind, target);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Robots.Count);
        }

        RobotTally tally = new(tag, order.Kind);
        foreach (RobotState robot in robots)
        {
            if (robot.Worker == null)
            {
                tally.Refuse(OrderRejection.NotAWorker);
                continue;
            }

            WorkerOrderRejection result = order.Kind switch
            {
                MatchOrderKind.AssignWorker => AssignWorker(robot.Id, target),
                MatchOrderKind.DeliverCargo => DeliverCargo(robot.Id, target),
                _ => Build(robot.Id, target),
            };
            AcceptReplacing(tally, robot, OrderRejections.From(result));
        }

        return tally.Outcome();
    }

    private OrderOutcome SubmitAttack(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnRobots(issuer, order, out List<RobotState> robots);
        EntityId target = order.Target;
        if (rejection == OrderRejection.None)
        {
            rejection = ValidateAttackTarget(issuer, target);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Robots.Count);
        }

        RobotTally tally = new(tag, order.Kind);
        foreach (RobotState robot in robots)
        {
            OrderRejection result = robot.Worker != null
                ? OrderRejections.From(WorkerAttack(robot.Id, target))
                : OrderRejections.From(Attack(robot.Id, target));
            AcceptReplacing(tally, robot, result);
        }

        return tally.Outcome();
    }

    private OrderOutcome SubmitRearm(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnRobots(issuer, order, out List<RobotState> robots);
        EntityId station = order.Target;
        if (rejection == OrderRejection.None && !station.IsNone)
        {
            rejection = ValidateOwnBuildingTarget(issuer, order.Kind, station);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Robots.Count);
        }

        RobotTally tally = new(tag, order.Kind);
        int alreadyFull = 0;
        foreach (RobotState robot in robots)
        {
            if (robot.Combat == null)
            {
                tally.Refuse(OrderRejection.NotACombatRobot);
            }
            else if (robot.Combat.IsMagazineFull)
            {
                alreadyFull++;
            }
            else
            {
                AcceptReplacing(tally, robot, OrderRejections.From(Rearm(robot.Id, station)));
            }
        }

        OrderOutcome outcome = tally.Outcome();
        return outcome.Accepted == 0 && outcome.Refused == 0 && alreadyFull > 0
            ? OrderOutcome.Refuse(tag, order.Kind, OrderRejection.MagazineFull, alreadyFull)
            : outcome;
    }

    private OrderOutcome SubmitSetAutoRearm(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnRobots(issuer, order, out List<RobotState> robots);
        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Robots.Count);
        }

        RobotTally tally = new(tag, order.Kind);
        foreach (RobotState robot in robots)
        {
            tally.Add(SetAutoRearm(robot.Id, order.Value != 0) ? OrderRejection.None : OrderRejection.NotACombatRobot);
        }

        return tally.Outcome();
    }

    private OrderOutcome SubmitQueued(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnRobots(issuer, order, out List<RobotState> robots);
        EntityId target = order.Target;
        var kind = (RobotOrderKind)order.Kind;
        if (rejection == OrderRejection.None)
        {
            rejection = order.Kind switch
            {
                MatchOrderKind.Move or MatchOrderKind.AttackMove => OrderRejection.None,
                MatchOrderKind.Attack => ValidateAttackTarget(issuer, target),
                MatchOrderKind.AssignWorker or MatchOrderKind.Build or MatchOrderKind.DeliverCargo => ValidateOwnBuildingTarget(issuer, order.Kind, target),
                MatchOrderKind.Rearm => target.IsNone ? OrderRejection.None : ValidateOwnBuildingTarget(issuer, order.Kind, target),
                _ => OrderRejection.NotQueueable,
            };
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Robots.Count);
        }

        List<EntityId> ids = IdsOf(robots);
        Vector3[] points = order.Kind is MatchOrderKind.Move or MatchOrderKind.AttackMove
            ? QueuedMoveSlots(ids, order.Point, order.Spacing)
            : Filled(order.Point, ids.Count);
        RobotTally tally = new(tag, order.Kind);
        for (int i = 0; i < robots.Count; i++)
        {
            RobotState robot = robots[i];
            QueuedOrder entry = new(kind, points[i], target, ResolveMoveStoppingDistance(order.StoppingDistance));
            QueueRejection queueable = EndsWithLoopingOrder(robot.Id) ? QueueRejection.AfterLoopingOrder : CanQueue(robot.Id, kind);
            if (queueable != QueueRejection.None)
            {
                tally.Refuse(OrderRejections.From(queueable));
            }
            else if (!HasCurrentOrder(robot) && robot.Queue.Count == 0)
            {
                tally.Add(StartQueuedOrder(robot.Id, entry) ? OrderRejection.None : UnstartableReason(order.Kind));
            }
            else
            {
                tally.Add(OrderRejections.From(Enqueue(robot.Id, entry)));
            }
        }

        return tally.Outcome();
    }

    /// <summary>A Robot that takes a plain Order drops its Order queue.</summary>
    private static void AcceptReplacing(RobotTally tally, RobotState robot, OrderRejection result)
    {
        if (result == OrderRejection.None)
        {
            robot.Queue.Clear();
        }

        tally.Add(result);
    }

    /// <summary>An attack target: a live Robot or building of an enemy Team that <paramref name="issuer"/> may target (not hidden by fog).</summary>
    /// <remarks>An id nothing has and an enemy the issuer can't target are refused alike, so the answer never tells what the fog hides.</remarks>
    private OrderRejection ValidateAttackTarget(SideId issuer, EntityId target)
    {
        if (TryGetTarget(target, out TargetShape shape) && MatchFormats.AreAllies(Settings.Format, shape.Side, issuer))
        {
            return OrderRejection.FriendlyTarget;
        }

        return Fog.CanTarget(issuer, target) ? OrderRejection.None : OrderRejection.TargetNotVisible;
    }

    /// <summary>The issuer's own live building an order for Robots goes to: a Resource Station, a Construction site or a Munitions Factory.</summary>
    /// <remarks>
    /// A building the issuer's Team doesn't know of is refused as an id nothing has, and an enemy one
    /// it remembers as not owned until it sees it gone.
    /// </remarks>
    private OrderRejection ValidateOwnBuildingTarget(SideId issuer, MatchOrderKind kind, EntityId target)
    {
        if (!Fog.HasDiscovered(issuer, target))
        {
            return kind switch
            {
                MatchOrderKind.Build => OrderRejection.InvalidConstructionSite,
                MatchOrderKind.Rearm => OrderRejection.NotAMunitionsFactory,
                _ => OrderRejection.NotAStation,
            };
        }

        return TryGetOwnLiveBuilding(issuer, target, out _) ? OrderRejection.None : OrderRejection.NotOwned;
    }

    private static OrderRejection UnstartableReason(MatchOrderKind kind) =>
        kind is MatchOrderKind.Move or MatchOrderKind.AttackMove ? OrderRejection.DestinationUnreachable : OrderRejection.TargetUnreachable;

    private static List<EntityId> IdsOf(List<RobotState> robots)
    {
        List<EntityId> ids = new(robots.Count);
        foreach (RobotState robot in robots)
        {
            ids.Add(robot.Id);
        }

        return ids;
    }

    private static Vector3[] Filled(Vector3 point, int count)
    {
        var points = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            points[i] = point;
        }

        return points;
    }
}
