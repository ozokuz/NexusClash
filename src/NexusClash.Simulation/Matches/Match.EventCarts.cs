using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Carts that bring Goods to an open Map event. The <see cref="CartState.Line"/> of such a Cart names the event, and the event's ground is a yard to it: a road has to lead there. It loads at a Depot of its Side, drives
/// there, puts everything down at once and comes back. What the event no longer takes goes home on it, as anything on a Cart without a line does.
/// </summary>
public sealed partial class Match
{
    /// <summary>Where a Cart can stand: a building, or the ground of an event.</summary>
    private readonly record struct CartStop(Vector3 Position, Vector2 Footprint, NavFootprint Ground);

    private OrderRejection SetEventCarts(SideId issuer, MatchOrder order)
    {
        if (_long is not LongEventState state || _fleet is not CartFleet fleet)
        {
            return OrderRejection.EventNotOpen;
        }

        if (order.Value <= 0)
        {
            return state.Carts.RemoveAll(each => each.Side == issuer && each.Event == order.Target) > 0 ? OrderRejection.None : OrderRejection.EventNotOpen;
        }

        if (TakerOf(order.Target) is not { Taker: ITakesDeliveries contest } run)
        {
            return OrderRejection.EventNotOpen;
        }

        OrderRejection rejection = order.Definition is not DefinitionId good || !contest.Wants(this, good) ? OrderRejection.NotWantedThere
            : Hosted(run, () => contest.RoomFor(this, issuer, good)) < contest.LeastPerTrip ? OrderRejection.EventHasEnough
            : StopOf(run, issuer) is not CartStop stop || fleet.Roads.DoorsOf(stop.Ground).Count == 0 ? OrderRejection.NoRoadToEvent
            : OrderRejection.None;
        if (rejection == OrderRejection.None)
        {
            state.Carts.RemoveAll(each => each.Side == issuer && each.Event == order.Target);
            state.Carts.Add(new EventCarts(issuer, order.Target, order.Definition!.Value, SimMath.Min(order.Value, EventRules!.Open!.MostCarts)));
        }

        return rejection;
    }

    /// <summary>The ground of <paramref name="run"/> that Carts of <paramref name="side"/> drive to: the nearest to its home among those meant for it.</summary>
    private CartStop? StopOf(EventSite run, SideId side) =>
        GroundOf(run, side, ((IEventHost)this).HomeOf(side) ?? default) is ReservedPlace ground ? new CartStop(ground.Position, ground.Size, ground.Footprint) : null;

    private CartStop StopAt(EntityId place, SideId side) => _buildingsById.TryGetValue(place, out BuildingState? building)
        ? new CartStop(building.Position, building.Footprint, building.NavFootprint)
        : StopOf(TakerOf(place)!, side)!.Value;

    private bool IsStop(EntityId place) => _buildingsById.ContainsKey(place) || TakerOf(place) != null;

    /// <summary>True for a Cart that comes from an event or drives to one: that way is its own, as each Side may have its own ground.</summary>
    private bool IsAtEvent(CartState cart) => cart.Line is { IsNone: false } line && (cart.At == line || cart.Goal == line);

    /// <summary>True when <paramref name="cart"/> may go to or stand at <paramref name="place"/>: a building that is open, or the event it drives for.</summary>
    private bool IsOpenFor(CartState cart, EntityId place) => IsOpenForGoods(place) || (cart.Line == place && TakerOf(place) != null);

    /// <summary>What <paramref name="cart"/> brings to the event it drives for; null when it drives for none, or for one that takes no more.</summary>
    private EventCarts? AskOf(CartState cart)
    {
        if (_long == null || cart.Line.IsNone)
        {
            return null;
        }

        foreach (EventCarts ask in _long.Carts)
        {
            if (ask.Side == cart.Side && ask.Event == cart.Line)
            {
                return ask;
            }
        }

        return null;
    }

    /// <summary>What the event of <paramref name="ask"/> still takes that no other Cart has on it.</summary>
    private int LacksOf(EventCarts ask, CartState? except)
    {
        if (TakerOf(ask.Event) is not { Taker: ITakesDeliveries contest } run)
        {
            return 0;
        }

        int lacks = Hosted(run, () => contest.RoomFor(this, ask.Side, ask.Good));
        foreach (CartState cart in _fleet!.Carts)
        {
            lacks -= cart != except && cart.Line == ask.Event && cart.Side == ask.Side && cart.Load?.Good == ask.Good ? cart.Amount : 0;
        }

        return SimMath.Max(0, lacks);
    }

    /// <summary>Gives each event the Carts that were asked for, takes them back once it needs no more, and forgets what is over.</summary>
    private void TickEventCarts(LongEventState state)
    {
        if (_fleet is not CartFleet fleet || _tick % CartLookTicks != 0)
        {
            return;
        }

        state.Carts.RemoveAll(ask => TakerOf(ask.Event) is not EventSite site || IsOutOfPlay(ask.Side) || (!site.AsksAgain && LacksOf(ask, null) == 0 && !AnyDrivesFor(fleet, ask)));
        foreach (EventCarts ask in state.Carts)
        {
            int count = 0;
            foreach (CartState cart in fleet.Carts)
            {
                count += cart.Line == ask.Event && cart.Side == ask.Side ? 1 : 0;
            }

            Vector3 start = StopAt(ask.Event, ask.Side).Position;
            for (; count < ask.Count && LacksOf(ask, null) > 0 && CartFor(fleet, ask.Side, start, isBorrowed: false) is CartState free; count++)
            {
                (free.Line, free.LookAgainAt) = (ask.Event, _tick);
            }

            if (count == 0 && LacksOf(ask, null) > 0 && CartFor(fleet, ask.Side, start, isBorrowed: true) is CartState borrowed)
            {
                (borrowed.Line, borrowed.LookAgainAt) = (ask.Event, _tick);
            }
        }

        foreach (CartState cart in fleet.Carts)
        {
            if (IsHomeward(cart) && (AskOf(cart) is not EventCarts ask || LacksOf(ask, null) == 0) && cart is { Load: null, At.IsNone: false } && !IsAbroad(cart))
            {
                cart.Line = EntityId.None;
            }
        }
    }

    /// <summary>True for a Cart that drove for an event which is over or needs no more: until it is back in a yard of its Side it brings home itself and what is on it.</summary>
    private bool IsHomeward(CartState cart) => _long != null && !cart.Line.IsNone && _fleet!.LineOf(cart.Line) == null && _offers?.DealOf(cart.Line) == null;

    private static bool AnyDrivesFor(CartFleet fleet, EventCarts ask)
    {
        foreach (CartState cart in fleet.Carts)
        {
            if (cart.Line == ask.Event && cart.Side == ask.Side && cart.Load != null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>As much of <paramref name="amount"/> as <paramref name="contest"/> has a use for: where it takes a price or a crate it is a number of whole ones.</summary>
    private static int WholeLoads(ITakesDeliveries contest, int amount) => amount - (amount % contest.LeastPerTrip);

    /// <summary>Puts down or takes on what it can for the event where <paramref name="cart"/> stands; true while it has to stay for that.</summary>
    private bool TryHandleForEvent(CartFleet fleet, CartState cart, EventCarts ask)
    {
        if (cart.Load is GoodAmount load)
        {
            if (cart.At != ask.Event || TakerOf(ask.Event) is not { Taker: ITakesDeliveries contest } run)
            {
                return false;
            }

            int taken = load.Good == ask.Good ? WholeLoads(contest, SimMath.Min(load.Amount, LacksOf(ask, cart))) : 0;
            if (taken == 0)
            {
                return false;
            }

            Hosted(run, () => contest.Take(this, cart.Side, load.Good, taken));
            NoteUsedFromHand(load with { Amount = taken });
            cart.SetLoad(load.Good, load.Amount - taken);
            BeginHandling(fleet, cart);
            return true;
        }

        if (IsAbroad(cart) || fleet.Stores.At(cart.At) is not { Depot: not null } || LacksOf(ask, null) is not (> 0 and int lacks) || TakerOf(ask.Event) is not { Taker: ITakesDeliveries taker })
        {
            return false;
        }

        int most = WholeLoads(taker, SimMath.Min(fleet.Rules.Capacity, lacks));
        int lies = WholeLoads(taker, SimMath.Min(most, fleet.Stores.FetchableAt(cart.At, ask.Good)));
        cart.Filling += CartLookTicks * TickRate.TickSeconds;
        if (lies == 0 || (lies < most && cart.Filling < fleet.Rules.FillSeconds) || !TryTakeInHand(cart.Side, AtBuilding(_buildingsById[cart.At]), new GoodAmount(ask.Good, lies)))
        {
            cart.Activity = CartActivity.WaitsForGoods;
            return lies > 0;
        }

        cart.SetLoad(ask.Good, lies);
        BeginHandling(fleet, cart);
        return true;
    }

    private EntityId NextGoalFor(CartFleet fleet, CartState cart, EventCarts ask)
    {
        if (cart.Load is GoodAmount load)
        {
            return load.Good == ask.Good && LacksOf(ask, cart) > 0 ? ask.Event : NearestDepotFor(fleet, cart, load.Good);
        }

        EntityId source = LacksOf(ask, null) > 0 ? NearestDepotWhere(fleet, cart, at => _stores!.FetchableAt(at.Building, ask.Good) > 0) : EntityId.None;
        return !source.IsNone ? source : IsAbroad(cart) ? NearestDepotWhere(fleet, cart, _ => true) : EntityId.None;
    }
}
