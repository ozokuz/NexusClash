using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Workers that bring Goods to an open Map event whose contest takes them (<see cref="ITakesDeliveries"/>). One goes to the building of its Side nearest the ground, takes a load out of the Stockpile there, carries it over
/// and goes again, until the Good is no longer wanted, none is left or it gets another Order. A load that doesn't get there is back in the Stockpile, or lies where it was dropped where Goods lie somewhere, so no Goods are lost.
/// </summary>
public sealed partial class Match
{
    /// <summary>The Workers that deliver, in Unit id order.</summary>
    private readonly List<DeliveryErrand> _deliveryErrands = [];

    /// <summary>What Worker <paramref name="unit"/> brings to the open event; null when it does something else.</summary>
    internal DeliveryErrand? DeliveryOf(EntityId unit)
    {
        int index = _deliveryErrands.IndexOf(unit);
        return index < 0 ? null : _deliveryErrands[index];
    }

    private bool IsDelivering(EntityId unit) => _deliveryErrands.Count > 0 && DeliveryOf(unit) != null;

    /// <summary>The event <paramref name="id"/> when it takes Goods now: the open one, one whose contest goes on after its Close, or a neutral people.</summary>
    private EventSite? TakerOf(EntityId id) => _event is { Taker: not null } open && open.Id == id ? open : _leftOpen is { Taker: not null } left && left.Id == id ? left : PeopleOf(id) is { Taker: not null } people ? people : null;

    /// <summary>The ground of the open event that <paramref name="side"/> goes to from <paramref name="from"/>: the nearest that is meant for it.</summary>
    internal ReservedPlace? GroundOfEventFor(SideId side, Vector3 from) => GroundOf(_event, side, from);

    /// <summary>The ground that <paramref name="unit"/> brings Goods to.</summary>
    internal ReservedPlace? GroundOfDeliveryBy(UnitState unit) => DeliveryOf(unit.Id) is DeliveryErrand errand ? GroundOf(TakerOf(errand.Event), unit.Side, unit.Position) : null;

    private ReservedPlace? GroundOf(EventSite? run, SideId side, Vector3 from)
    {
        ReservedPlace? nearest = null;
        foreach (int index in run?.Grounds ?? [])
        {
            ReservedPlace ground = _eventGrounds[index];
            if (ground.For.Contains(side) && (nearest == null || SimMath.LengthSquared(ground.Position - from) < SimMath.LengthSquared(nearest.Position - from)))
            {
                nearest = ground;
            }
        }

        return nearest;
    }

    private OrderOutcome SubmitDeliver(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection == OrderRejection.None)
        {
            rejection = TakerOf(order.Target)?.Taker is not ITakesDeliveries contest ? OrderRejection.EventNotOpen
                : order.Definition is not DefinitionId good || !contest.Wants(this, good) ? OrderRejection.NotWantedThere
                : PeopleOf(order.Target)?.IsShutTo(issuer) == true ? OrderRejection.PeopleShutGate
                : Hosted(TakerOf(order.Target)!, () => contest.RoomFor(this, issuer, good)) < contest.LeastPerTrip ? OrderRejection.EventHasEnough
                : !HasForEvent(issuer, good, contest.LeastPerTrip) && !units.Exists(unit => DeliveryOf(unit.Id) is { } running && running.Good == good && running.Event == order.Target) ? OrderRejection.NotEnoughGoods
                : OrderRejection.None;
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState unit in units)
        {
            OrderRejection refused = SendWithGoods(unit, TakerOf(order.Target)!, order.Definition!.Value);
            if (refused == OrderRejection.None)
            {
                unit.Queue.Clear();
            }

            tally.Add(refused);
        }

        return tally.Outcome();
    }

    private OrderRejection SendWithGoods(UnitState unit, EventSite to, DefinitionId good)
    {
        if (unit.Gathering == null || unit.Hero != null)
        {
            return OrderRejection.CannotDeliver;
        }

        // One that is sent again goes on with its load.
        if (DeliveryOf(unit.Id) is { } running && running.Good == good && running.Event == to.Id)
        {
            return OrderRejection.None;
        }

        if (SourceFor(unit, to, good) is not BuildingState source || !TryPlanWalkTo(unit, source, out Vector3 point, out Vector3[]? path))
        {
            return OrderRejection.DestinationUnreachable;
        }

        ClearOrders(unit);
        _deliveryErrands.Add(new DeliveryErrand(unit.Id, unit.Side, good, source.Id, 0, to.Id));
        _deliveryErrands.Sort((a, b) => a.Unit.CompareTo(b.Unit));
        WalkPlanned(unit, point, path);
        return OrderRejection.None;
    }

    /// <summary>The finished building of its Side that lies nearest the ground <paramref name="unit"/> brings Goods to, where Goods lie somewhere one that has some of <paramref name="good"/>; null without one.</summary>
    private BuildingState? SourceFor(UnitState unit, EventSite to, DefinitionId good)
    {
        BuildingState? nearest = null;
        if (GroundOf(to, unit.Side, unit.Position) is ReservedPlace ground)
        {
            foreach (BuildingState building in _buildings)
            {
                if (building.Side == unit.Side && building.IsOperational && (nearest == null || DistanceToEdge(building, ground.Position) < DistanceToEdge(nearest, ground.Position))
                    && (_stores == null || AvailableAt(unit.Side, building, good) > 0))
                {
                    nearest = building;
                }
            }
        }

        return nearest;
    }

    /// <summary>One tick of a Worker that delivers: it walks on, loads or unloads.</summary>
    private void TickDelivery(UnitState unit)
    {
        if (_deliveryErrands.Count == 0 || DeliveryOf(unit.Id) is not DeliveryErrand errand)
        {
            return;
        }

        if (TakerOf(errand.Event) is not { Taker: ITakesDeliveries contest } run || Hosted(run, () => contest.RoomFor(this, unit.Side, errand.Good)) is var room && room < contest.LeastPerTrip || GroundOf(run, unit.Side, unit.Position) is not ReservedPlace ground)
        {
            FinishDelivery(unit);
            return;
        }

        if (errand.Load > 0)
        {
            if (!StepTo(unit, ground.Footprint, FinishDelivery))
            {
                return;
            }

            int taken = SimMath.Min(errand.Load, room);
            Hosted(run, () => contest.Take(this, unit.Side, errand.Good, taken));
            NoteUsedFromHand(new GoodAmount(errand.Good, taken));
            SetDelivery(errand with { Load = 0 });
            Refund(errand with { Load = errand.Load - taken }, unit.Position);
            return;
        }

        if (!_buildingsById.TryGetValue(errand.Source, out BuildingState? source) || !source.IsOperational || source.Side != unit.Side || (_stores != null && AvailableAt(unit.Side, source, errand.Good) == 0))
        {
            source = SourceFor(unit, run, errand.Good);
            if (source == null)
            {
                FinishDelivery(unit);
                return;
            }

            SetDelivery(errand with { Source = source.Id });
        }

        if (!StepTo(unit, source.NavFootprint, FinishDelivery))
        {
            return;
        }

        int load = SimMath.Min(SimMath.Min(EventLoadOf(contest.PerTrip), room), AvailableAt(unit.Side, source, errand.Good));
        if (load < contest.LeastPerTrip || !TryLoadForEvent(unit.Side, source, errand.Good, load))
        {
            FinishDelivery(unit);
            return;
        }

        SetDelivery(errand with { Source = source.Id, Load = load });
    }

    /// <summary>True once <paramref name="unit"/> stands at <paramref name="ground"/>; until then it walks there, and <paramref name="giveUp"/> is what it does when there is no way.</summary>
    private bool StepTo(UnitState unit, NavFootprint ground, Action<UnitState> giveUp)
    {
        if (StepTowards(unit, ground) is bool isThere)
        {
            return isThere;
        }

        giveUp(unit);
        return false;
    }

    /// <summary>How much of <paramref name="good"/> <paramref name="side"/> has at the open event or on the way there. What it fetches from one is nobody's before it is home. It is still worth something to it.</summary>
    private int AtEventOf(SideId side, DefinitionId good)
    {
        int amount = _event?.Contest?.HeldOf(side, good) ?? 0;
        foreach (DeliveryErrand errand in _deliveryErrands)
        {
            amount += errand.Side == side && errand.Good == good ? errand.Load : 0;
        }

        return amount;
    }

    private void SetDelivery(DeliveryErrand errand) => _deliveryErrands[_deliveryErrands.IndexOf(errand.Unit)] = errand;

    private void Refund(DeliveryErrand errand, Vector3 at)
    {
        if (errand.Load > 0)
        {
            GiveBack(errand.Side, new GoodAmount(errand.Good, errand.Load), at);
        }
    }

    /// <summary>Ends what <paramref name="unit"/> brings, as it does something else from now on.</summary>
    private void DropDelivery(EntityId unit)
    {
        if (_deliveryErrands.Count > 0 && DeliveryOf(unit) is DeliveryErrand errand)
        {
            _deliveryErrands.Remove(errand);
            Refund(errand, _unitsById.TryGetValue(unit, out UnitState? carrier) ? carrier.Position : default);
        }
    }

    /// <summary>Sends <paramref name="unit"/> home, as there is nothing more to bring.</summary>
    private void FinishDelivery(UnitState unit)
    {
        DropDelivery(unit.Id);
        unit.Mover.Stop(this);
        if (unit.Queue.Count == 0)
        {
            SendHome(unit);
        }
    }

    /// <summary>Drops the errands of those who are gone.</summary>
    private void TickDeliveries()
    {
        for (int i = _deliveryErrands.Count - 1; i >= 0; i--)
        {
            if (!_unitsById.TryGetValue(_deliveryErrands[i].Unit, out UnitState? unit) || !unit.IsAlive)
            {
                DropDelivery(_deliveryErrands[i].Unit);
            }
        }
    }

    /// <summary>Sends those home who bring something to an event that takes no more.</summary>
    private void EndDeliveries()
    {
        TickDeliveries();
        foreach (DeliveryErrand errand in _deliveryErrands.ToArray())
        {
            if (TakerOf(errand.Event) == null)
            {
                FinishDelivery(_unitsById[errand.Unit]);
            }
        }
    }
}
