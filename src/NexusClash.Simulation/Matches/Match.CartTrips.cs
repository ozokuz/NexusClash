using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Offers;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What each Cart does next: it loads where its line begins, brings that to where it ends, takes what goes back from there, and starts again.
/// What is on it is reserved as a hauler's load is, from when it is loaded until it is put down. One whose line, Depot or road went away
/// brings its Goods to the Depot of its Side with room that a road leads to the quickest.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far around a Cart beside the road it looks for the road to get back on, in metres.</summary>
    private static ReadOnlySpan<float> RoadLookouts => [0.5f, 2f, 4f];

    /// <summary>One tick of a Cart, before the traffic moves it.</summary>
    private void TickCart(CartFleet fleet, CartState cart)
    {
        TickPuller(fleet, cart);
        if (cart is { CanDrive: true, Route.Count: > 0 } && (IsGroundClosed(cart.Position) || IsBuriedAt(cart.Position) || WaitsOnBank(cart)))
        {
            cart.Activity = CartActivity.WaitsForGround;
            return;
        }

        if (cart is { CanDrive: true, Route.Count: > 0, NeedsRoute: false } && WaitsOutStorm(cart))
        {
            cart.Activity = CartActivity.WaitsOutStorm;
            return;
        }

        if (cart.IsOnRoad)
        {
            TickOnRoad(fleet, cart);
            return;
        }

        if (cart.IsBroken)
        {
            TickMending(fleet, cart);
            return;
        }

        if (cart.Handling > 0f)
        {
            Handle(fleet, cart);
            return;
        }

        if (!cart.Goal.IsNone && !cart.NeedsRoute && cart.Route.Count > 0)
        {
            // It waits for a place on the road, which the traffic gives it.
            cart.Activity = !cart.IsHarnessed ? CartActivity.NeedsPuller : cart.Waited > CartLookTicks ? CartActivity.InQueue : CartActivity.Driving;
            return;
        }

        if (!cart.IsHarnessed)
        {
            cart.Activity = NeedsPuller(fleet, cart) ? CartActivity.NeedsPuller : CartActivity.Free;
            return;
        }

        if (_tick < cart.LookAgainAt)
        {
            return;
        }

        cart.LookAgainAt = _tick + CartLookTicks;
        Decide(fleet, cart);
    }

    private void TickOnRoad(CartFleet fleet, CartState cart)
    {
        cart.Activity = cart.IsBroken ? CartActivity.Broken : cart.IsHeldUp ? CartActivity.HeldUp : !cart.IsHarnessed ? CartActivity.NeedsPuller
            : cart.Waited > CartLookTicks ? CartActivity.InQueue : CartActivity.Driving;

        // It rolls on to the last place it holds before it looks where to go from there.
        if (!cart.NeedsRoute || !cart.CanDrive || cart.Front < cart.Reserved || _waysLeft <= 0)
        {
            return;
        }

        _waysLeft--;
        if (cart.Goal.IsNone || !IsOpenFor(cart, cart.Goal))
        {
            cart.Goal = NextGoalOf(fleet, cart);
        }

        if (cart.Goal.IsNone || !TryFindWayOnRoad(fleet, cart))
        {
            PullOver(fleet, cart);
            return;
        }

        TakeWay(fleet, cart);
    }

    /// <summary>A Cart that stands in a yard or beside the road does the next thing it can: put down, take on, or set off.</summary>
    private void Decide(CartFleet fleet, CartState cart)
    {
        if (!cart.At.IsNone && IsOpenFor(cart, cart.At) && TryHandleHere(fleet, cart))
        {
            return;
        }

        if (cart.Load != null && _waysLeft <= 0)
        {
            cart.LookAgainAt = _tick;
            return;
        }

        cart.Goal = NextGoalOf(fleet, cart);
        if (cart.Goal.IsNone || cart.Goal == cart.At)
        {
            cart.Goal = EntityId.None;
            cart.NeedsRoute = false;
            if (cart.Load == null && cart.Line.IsNone)
            {
                cart.Activity = CartActivity.Free;
                ReleasePuller(fleet, cart);
            }

            return;
        }

        if (RushedOf(cart.Side) == null && WaitsForConvoy(fleet, cart))
        {
            cart.Goal = EntityId.None;
            cart.NeedsRoute = false;
            cart.Activity = CartActivity.WaitsForConvoy;
            return;
        }

        SetOffOnRoad(fleet, cart);
    }

    /// <summary>Puts down or takes on what it can where <paramref name="cart"/> stands; true while it has to stay for that.</summary>
    private bool TryHandleHere(CartFleet fleet, CartState cart)
    {
        if (_offers?.DealOf(cart.Line) is DealState deal && (cart.Load == null || cart.At == deal.Place || IsInbound(deal, cart)))
        {
            return TryHandleForDeal(fleet, cart, deal);
        }

        if (AskOf(cart) is EventCarts ask)
        {
            return TryHandleForEvent(fleet, cart, ask);
        }

        // Another Side takes nothing from it but for a deal.
        if (IsAbroad(cart))
        {
            return false;
        }

        if (RushedOf(cart.Side) is BuildingState rushed)
        {
            if (TryHandleForRush(fleet, cart, rushed))
            {
                return true;
            }

            // On to where it is wanted, not back down here.
            if (cart.Load == null || BringsToRush(fleet, cart, rushed))
            {
                return false;
            }
        }

        LocalStores stores = fleet.Stores;
        CartLine? line = fleet.LineOf(cart.Line);
        if (cart.Load is GoodAmount load)
        {
            EntityId end = line?.EndFor(load.Good) ?? EntityId.None;
            if (!end.IsNone && end != cart.At)
            {
                return false;
            }

            if (stores.HaulOf(cart.Id) is not Haul haul || haul.To != cart.At)
            {
                stores.Reserve(cart.Id, load.Good, EntityId.None, cart.At, load.Amount);
            }

            if (stores.HaulOf(cart.Id) != null)
            {
                BeginHandling(fleet, cart);
                return true;
            }

            cart.Activity = CartActivity.WaitsForRoom;
            return !end.IsNone;
        }

        if (line == null || line.OtherEnd(cart.At).IsNone)
        {
            return false;
        }

        bool goesThere = cart.At == line.From;
        if ((goesThere ? line.Good : line.ReturnGood) is not DefinitionId good || stores.At(cart.At) is not BuildingStores here)
        {
            return false;
        }

        EntityId to = line.OtherEnd(cart.At);
        int lies = stores.FetchableAt(cart.At, good);
        int spare = SimMath.Max(0, lies - here.KeepOf(stores.IndexOf(good)));
        int amount = SimMath.Min(LoadOf(fleet, cart), SimMath.Min(spare, RoomToBring(to, good)));
        cart.Filling += CartLookTicks * TickRate.TickSeconds;
        if (amount >= LoadOf(fleet, cart) || (amount > 0 && (!goesThere || cart.Filling >= fleet.Rules.FillSeconds)))
        {
            stores.Reserve(cart.Id, good, cart.At, to, amount);
            BeginHandling(fleet, cart);
            return true;
        }

        cart.Activity = spare > amount ? CartActivity.WaitsForRoom : lies > spare ? CartActivity.WaitsForKeep : CartActivity.WaitsForGoods;
        return goesThere;
    }

    private static void BeginHandling(CartFleet fleet, CartState cart)
    {
        cart.Filling = 0f;
        cart.Handling = SimMath.Max(TickRate.TickSeconds, fleet.Rules.LoadSeconds);
        cart.Activity = CartActivity.Loading;
    }

    /// <summary>Goes on with loading or unloading. What was reserved may have been called off meanwhile, as when the Depot at the other end is gone.</summary>
    private void Handle(CartFleet fleet, CartState cart)
    {
        if (!cart.IsHarnessed)
        {
            cart.Activity = CartActivity.NeedsPuller;
            return;
        }

        cart.Activity = CartActivity.Loading;
        cart.Handling -= TickRate.TickSeconds;
        if (cart.Handling > 0f)
        {
            return;
        }

        cart.Handling = 0f;
        LocalStores stores = fleet.Stores;
        if (stores.HaulOf(cart.Id) is Haul haul)
        {
            if (!haul.IsPickedUp)
            {
                stores.PickUp(cart.Id);
                cart.SetLoad(haul.Good, haul.Amount);
                NoteHandled(cart, haul, isLoaded: true);
            }
            else if (haul.To == cart.At)
            {
                haul = PayRoadTax(stores, cart, haul);
                stores.PutDown(cart.Id);
                cart.SetLoad(haul.Good, cart.Amount - haul.Amount);
                fleet.LineOf(cart.Line)?.NoteDelivered(cart.At, haul.Good, haul.Amount);
                NoteHandled(cart, haul, isLoaded: false);
                NoteBroughtOtherwise(cart.Side, haul.To, haul.Good);
            }
        }

        Decide(fleet, cart);
    }

    /// <summary>Where <paramref name="cart"/> has to go next; none when nowhere.</summary>
    private EntityId NextGoalOf(CartFleet fleet, CartState cart)
    {
        if (_offers?.DealOf(cart.Line) is DealState deal)
        {
            return NextGoalFor(fleet, cart, deal);
        }

        if (AskOf(cart) is EventCarts ask)
        {
            return NextGoalFor(fleet, cart, ask);
        }

        if (RushedOf(cart.Side) is BuildingState rushed && (cart.Load == null || BringsToRush(fleet, cart, rushed)))
        {
            return NextGoalFor(fleet, cart, rushed);
        }

        CartLine? line = fleet.LineOf(cart.Line);
        if (cart.Load is GoodAmount load)
        {
            EntityId end = line?.EndFor(load.Good) ?? EntityId.None;
            return !end.IsNone && IsOpenForGoods(end) ? end : NearestDepotFor(fleet, cart, load.Good);
        }

        return line == null ? (IsAbroad(cart) || IsTaken(cart.Id) || (IsHomeward(cart) && cart.At.IsNone) ? NearestDepotWhere(fleet, cart, _ => true) : EntityId.None) : cart.At == line.From ? line.To : line.From;
    }

    /// <summary>
    /// The HQ or Depot of its Side with room for what is on <paramref name="cart"/> to which its road leads the quickest. The room is kept for
    /// it from now on. None when all are full, or when no road leads to one: then it says so.
    /// </summary>
    private EntityId NearestDepotFor(CartFleet fleet, CartState cart, DefinitionId good)
    {
        LocalStores stores = fleet.Stores;
        if (stores.HaulOf(cart.Id) is Haul { IsPickedUp: true } known && IsOpenForGoods(known.To))
        {
            return known.To;
        }

        EntityId nearest = QuickestDepotFor(fleet, cart, at => stores.RoomAt(at.Building, good) > 0, out bool hasRoom);
        cart.Activity = hasRoom ? CartActivity.NoRoad : CartActivity.WaitsForRoom;
        if (!nearest.IsNone)
        {
            stores.Reserve(cart.Id, good, EntityId.None, nearest, cart.Amount);
        }

        return nearest;
    }

    /// <summary>
    /// The HQ or Depot of its Side, among those <paramref name="isFit"/> says yes to, to which the road leads <paramref name="cart"/> the quickest; none when it leads to none of
    /// them. Then it looks again only after a while. <paramref name="hasAny"/> says whether there is one at all.
    /// </summary>
    private EntityId QuickestDepotFor(CartFleet fleet, CartState cart, System.Func<BuildingStores, bool> isFit, out bool hasAny)
    {
        List<int> doors = [];
        Dictionary<int, EntityId> depotAt = [];
        hasAny = false;
        foreach (BuildingStores at in fleet.Stores.Buildings)
        {
            if (at.Side != cart.Side || at.Depot == null || !IsOpenForGoods(at.Building) || !isFit(at))
            {
                continue;
            }

            hasAny = true;
            foreach (int door in fleet.Roads.DoorsOf(_buildingsById[at.Building].NavFootprint))
            {
                if (depotAt.TryAdd(door, at.Building))
                {
                    doors.Add(door);
                }
            }
        }

        if (doors.Count == 0)
        {
            return EntityId.None;
        }

        _waysLeft--;
        if (!fleet.Roads.TryFindRoute(StartOf(fleet, cart), doors, _way, shut: ShutCellsFor(ClosedTo(cart))))
        {
            cart.LookAgainAt = _tick + TicksOf(fleet.Rules.NoWaySeconds);
            return EntityId.None;
        }

        return depotAt[_way[^1]];
    }

    /// <summary>Finds the way to where <paramref name="cart"/> goes; the traffic lets it onto the road as soon as there is room.</summary>
    private void SetOffOnRoad(CartFleet fleet, CartState cart)
    {
        cart.NeedsRoute = true;
        cart.DropRoute();
        if (_waysLeft <= 0)
        {
            cart.LookAgainAt = _tick;
            return;
        }

        _waysLeft--;
        IReadOnlyList<int>? way = cart.At.IsNone || IsAtEvent(cart) ? WayTo(fleet, cart) : CartWay(fleet, ClosedTo(cart), cart.At, cart.Goal);
        if (way == null)
        {
            // Others may have the room it can't get to, and next time it looks for a Depot anew.
            fleet.Stores.Cancel(cart.Id);
            cart.Activity = CartActivity.NoRoad;
            cart.LookAgainAt = _tick + TicksOf(fleet.Rules.NoWaySeconds);
            return;
        }

        cart.Route.AddRange(way);
        cart.NeedsRoute = false;
        cart.Waited = 0;
        cart.Activity = CartActivity.Driving;
        if (!cart.At.IsNone)
        {
            // It drives off from the side it leaves by, not through the building.
            (cart.Spot, cart.SpotYaw) = YardSpotOf(fleet, StopAt(cart.At, cart.Side), way[0], except: cart);
        }
    }

    private List<int>? WayTo(CartFleet fleet, CartState cart) =>
        fleet.Roads.TryFindRoute(StartOf(fleet, cart), fleet.Roads.DoorsOf(StopAt(cart.Goal, cart.Side).Ground), _way, shut: ShutCellsFor(ClosedTo(cart))) ? _way : null;

    /// <summary>The cells from which <paramref name="cart"/> can set off: the last it holds on the road, those at the building it stands at, or those nearest to it beside the road.</summary>
    private List<int> StartOf(CartFleet fleet, CartState cart)
    {
        if (cart.IsOnRoad)
        {
            return [cart.Route[cart.Reserved / 2]];
        }

        if (!cart.At.IsNone)
        {
            return fleet.Roads.DoorsOf(StopAt(cart.At, cart.Side).Ground);
        }

        foreach (float reach in RoadLookouts)
        {
            List<int> near = fleet.Roads.DoorsOf(new NavFootprint(cart.Position, new Vector2(reach)));
            if (near.Count > 0)
            {
                return near;
            }
        }

        return [];
    }
}
