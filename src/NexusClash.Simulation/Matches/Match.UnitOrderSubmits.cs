using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>The checks and application of each order for Units, plain and queued (Shift).</summary>
public sealed partial class Match
{
    private OrderOutcome SubmitGroupMove(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        RefuseWalls(units, tally);
        List<EntityId> ids = IdsOf(units);
        IReadOnlyList<MoveSlot?> slots = PortalAt(issuer, order.Point) is AbilityArea portal
            ? PlanMoveInto(ids, portal.Position)
            : PlanMove(ids, order.Point, order.Spacing);
        float stoppingDistance = ResolveMoveStoppingDistance(order.StoppingDistance);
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
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        EntityId target = order.Target;
        if (rejection == OrderRejection.None)
        {
            rejection = order.Kind == MatchOrderKind.GatherPile ? ValidatePileTarget(issuer, target) : ValidateOwnBuildingTarget(issuer, order.Kind, target);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState unit in units)
        {
            WorkerOrderRejection result = order.Kind switch
            {
                MatchOrderKind.AssignWorker => AssignWorker(unit.Id, target),
                MatchOrderKind.DeliverCargo => DeliverCargo(unit.Id, target),
                MatchOrderKind.GatherPile => GatherPile(unit.Id, target),
                _ => Build(unit.Id, target),
            };
            AcceptReplacing(tally, unit, OrderRejections.From(result));
        }

        return tally.Outcome();
    }

    private OrderOutcome SubmitAttack(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        EntityId target = order.Target;
        if (rejection == OrderRejection.None)
        {
            rejection = ValidateAttackTarget(issuer, target);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        RefuseWalls(units, tally);
        foreach (UnitState unit in units)
        {
            AcceptReplacing(tally, unit, OrderRejections.From(Attack(unit.Id, target)));
        }

        return tally.Outcome();
    }

    private OrderOutcome SubmitRearm(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        EntityId station = order.Target;
        if (rejection == OrderRejection.None && !station.IsNone)
        {
            rejection = ValidateOwnBuildingTarget(issuer, order.Kind, station);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        int alreadyFull = 0;
        foreach (UnitState unit in units)
        {
            if (CanRearm(unit) && IsSupplied(unit))
            {
                alreadyFull++;
            }
            else
            {
                AcceptReplacing(tally, unit, OrderRejections.From(Rearm(unit.Id, station)));
            }
        }

        OrderOutcome outcome = tally.Outcome();
        return outcome.Accepted == 0 && outcome.Refused == 0 && alreadyFull > 0
            ? OrderOutcome.Refuse(tag, order.Kind, Mode.Supply != null ? OrderRejection.PackFull : OrderRejection.MagazineFull, alreadyFull)
            : outcome;
    }

    private OrderOutcome SubmitSetAutoRearm(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState unit in units)
        {
            tally.Add(SetAutoRearm(unit.Id, order.Value != 0) ? OrderRejection.None : OrderRejection.CannotRearm);
        }

        return tally.Outcome();
    }

    private OrderOutcome SubmitQueued(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        EntityId target = order.Target;
        UnitOrderKind kind = order.Kind == MatchOrderKind.TakeApart ? UnitOrderKind.TakeApart : (UnitOrderKind)order.Kind;
        if (rejection == OrderRejection.None)
        {
            rejection = order.Kind switch
            {
                MatchOrderKind.Move or MatchOrderKind.AttackMove => OrderRejection.None,
                MatchOrderKind.Attack => ValidateAttackTarget(issuer, target),
                MatchOrderKind.AssignWorker or MatchOrderKind.Build or MatchOrderKind.DeliverCargo => ValidateOwnBuildingTarget(issuer, order.Kind, target),
                MatchOrderKind.Rearm => target.IsNone ? OrderRejection.None : ValidateOwnBuildingTarget(issuer, order.Kind, target),
                MatchOrderKind.Retrain => ValidateRetrainTarget(issuer, order),
                MatchOrderKind.GatherPile => ValidatePileTarget(issuer, target),
                MatchOrderKind.Steal => ValidateStealTarget(issuer, target),
                MatchOrderKind.Carry => ValidateCarry(issuer, order),
                MatchOrderKind.Clear or MatchOrderKind.TakeApart => ValidateClear(issuer, new ClearErrand(target, order.Area, LooksAgain: false, WithCare: order.Kind == MatchOrderKind.TakeApart)),
                _ => OrderRejection.NotQueueable,
            };
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        RefuseWalls(units, tally);
        List<EntityId> ids = IdsOf(units);
        Vector3[] points = order.Kind == MatchOrderKind.GatherPile && TryGetPile(target, out GroundPile? pile) ? Filled(pile.Position, ids.Count)
            : order.Kind is not (MatchOrderKind.Move or MatchOrderKind.AttackMove) ? Filled(order.Point, ids.Count)
            : PortalAt(issuer, order.Point) is AbilityArea portal ? Filled(portal.Position, ids.Count)
            : QueuedMoveSlots(ids, order.Point, order.Spacing);
        for (int i = 0; i < units.Count; i++)
        {
            UnitState unit = units[i];
            QueuedOrder entry = new(kind, points[i], target, ResolveMoveStoppingDistance(order.StoppingDistance),
                order.Kind is MatchOrderKind.Retrain or MatchOrderKind.Carry ? order.Definition : null)
            {
                From = order.Kind == MatchOrderKind.Carry ? order.CarryFrom : EntityId.None,
                Area = order.Kind == MatchOrderKind.Clear && target.IsNone ? order.Area : default,
            };
            QueueRejection queueable = EndsWithLoopingOrder(unit.Id) ? QueueRejection.AfterLoopingOrder : CanQueue(unit.Id, entry);
            if (queueable != QueueRejection.None)
            {
                tally.Refuse(OrderRejections.From(queueable));
            }
            else if (!HasCurrentOrder(unit) && unit.Queue.Count == 0)
            {
                tally.Add(StartQueuedOrder(unit.Id, entry) ? OrderRejection.None : UnstartableReason(order.Kind));
            }
            else
            {
                tally.Add(OrderRejections.From(Enqueue(unit.Id, entry)));
            }
        }

        return tally.Outcome();
    }

    /// <summary>A Unit that takes a plain Order drops its Order queue.</summary>
    private static void AcceptReplacing(UnitTally tally, UnitState unit, OrderRejection result)
    {
        if (result == OrderRejection.None)
        {
            unit.Queue.Clear();
        }

        tally.Add(result);
    }

    /// <summary>An attack target: a live Unit or building of an enemy Team that <paramref name="issuer"/> may target (not hidden by fog).</summary>
    /// <remarks>An id nothing has and an enemy the issuer can't target are refused alike, so the answer never tells what the fog hides.</remarks>
    private OrderRejection ValidateAttackTarget(SideId issuer, EntityId target)
    {
        if (TryGetTarget(target, out TargetShape shape) && AreAllies(shape.Side, issuer))
        {
            return OrderRejection.FriendlyTarget;
        }

        return !Fog.CanTarget(issuer, target) ? OrderRejection.TargetNotVisible
            : IsInFlight(target) ? OrderRejection.TargetInFlight
            : IsAtPeace(target) ? OrderRejection.InFreePort
            : OrderRejection.None;
    }

    /// <summary>The issuer's own live building an order for Units goes to: a Resource Station, a Construction site or a Munitions Factory.</summary>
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

    private static List<EntityId> IdsOf(List<UnitState> units)
    {
        List<EntityId> ids = new(units.Count);
        foreach (UnitState unit in units)
        {
            ids.Add(unit.Id);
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
