using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Offers;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What Carts do for a deal. The <see cref="CartState.Line"/> of such a Cart names the deal. It loads what the deal still lacks at a Depot of
/// its Side, with its place at the other end reserved, puts it down there, and brings home what lies there for its Side. Homewards it drives
/// as any Cart with a load and without a line does. It only ever waits in a yard, never on the road (ADR 0027).
/// </summary>
public sealed partial class Match
{
    internal List<CartState> CartsOn(DealState deal)
    {
        List<CartState> carts = [];
        foreach (CartState cart in _fleet!.Carts)
        {
            if (cart.Line == deal.Id)
            {
                carts.Add(cart);
            }
        }

        return carts;
    }

    /// <summary>True while a Cart has something for <paramref name="deal"/> on it, or loads it.</summary>
    private bool HasLoadUnderWay(DealState deal) => CartsOn(deal).Exists(cart => cart.Load != null || _stores!.HaulOf(cart.Id) != null);

    /// <summary>True while a Cart of <paramref name="deal"/> isn't back in a yard of its own Side. Until then it is under the roof of the deal, also when that is over.</summary>
    private bool HasCartsOut(DealState deal) => CartsOn(deal).Exists(cart => cart is not { Load: null, Handling: <= 0f } || cart.At.IsNone || IsAbroad(cart));

    /// <summary>What of this round nobody has brought or loaded yet.</summary>
    private int LacksOf(DealState deal)
    {
        if (!deal.IsReady)
        {
            return 0;
        }

        int lacks = deal.Brings.Amount - deal.Brought - deal.Forgiven;
        foreach (CartState cart in CartsOn(deal))
        {
            lacks -= IsInbound(deal, cart) ? cart.Amount : _stores!.HaulOf(cart.Id) is { IsPickedUp: false } haul && haul.To == deal.Place ? haul.Amount : 0;
        }

        return SimMath.Max(0, lacks);
    }

    /// <summary>What lies there for the Driver and no Cart is loading.</summary>
    private GoodAmount? WaitsAtPost(DealState deal)
    {
        GoodAmount? waits = deal.ToReturn > 0 ? deal.Brings with { Amount = deal.ToReturn }
            : deal.Bought > 0 ? deal.Fetches!.Value with { Amount = deal.Bought }
            : null;
        if (waits is not GoodAmount goods)
        {
            return null;
        }

        goods = goods with { Amount = goods.Amount - LoadingAtPost(deal, goods.Good) };
        return goods.Amount > 0 ? goods : null;
    }

    /// <summary>How much of the <paramref name="good"/> that lies there for the Driver its Carts are loading.</summary>
    private int LoadingAtPost(DealState deal, DefinitionId good)
    {
        int loading = 0;
        foreach (CartState cart in CartsOn(deal))
        {
            loading += _stores!.HaulOf(cart.Id) is { FromRole: StoreRole.Guests, IsPickedUp: false } haul && haul.Good == good ? haul.Amount : 0;
        }

        return loading;
    }

    /// <summary>
    /// What running deals bring to a Depot, as lines: each Good they bring has its part of the room there like what any line brings, so that a deal
    /// neither fills a Depot nor waits for room that is kept for others.
    /// </summary>
    private IEnumerable<CartLine> DealsAsLines()
    {
        foreach (DealState deal in _offers?.Deals ?? [])
        {
            if (deal is { End: null, Fetches: null } && !deal.Place.IsNone)
            {
                yield return new CartLine(EntityId.None, deal.Host, EntityId.None, deal.Place, deal.Brings.Good, wanted: 0);
            }
            else if (deal.Fetches is GoodAmount part && (deal.End == null || deal.Bought + deal.ToReturn > 0) && _buildingsById.TryGetValue(deal.Place, out BuildingState? post)
                && NearestDepotByRoad(_fleet!, deal.Driver, OpenedBy(ClosedTo(deal.Driver), post.Side), post.Id, _ => true, out _) is { IsNone: false } home)
            {
                yield return new CartLine(EntityId.None, deal.Driver, EntityId.None, home, deal.ToReturn > 0 ? deal.Brings.Good : part.Good, wanted: 0);
            }
        }
    }

    /// <summary>True for a Cart that brings a part of <paramref name="deal"/>. Once it is over everything on its Carts goes home.</summary>
    private static bool IsInbound(DealState deal, CartState cart) => deal.End == null && cart.Load is GoodAmount load && load.Good == deal.Brings.Good;

    /// <summary>True for a Cart in the yard of another Side, or at an event.</summary>
    private bool IsAbroad(CartState cart) => !cart.At.IsNone && (_buildingsById.TryGetValue(cart.At, out BuildingState? yard) ? yard.Side != cart.Side : TakerOf(cart.At) != null);

    /// <summary>Puts down or takes on what it can for <paramref name="deal"/> where <paramref name="cart"/> stands; true while it has to stay for that.</summary>
    private bool TryHandleForDeal(CartFleet fleet, CartState cart, DealState deal)
    {
        LocalStores stores = _stores!;
        if (cart.Load is GoodAmount load)
        {
            if (cart.At != deal.Place || !IsInbound(deal, cart))
            {
                return false;
            }

            if (stores.HaulOf(cart.Id) is not Haul haul || haul.To != cart.At)
            {
                stores.Reserve(cart.Id, load.Good, EntityId.None, cart.At, load.Amount, into: IntoAt(deal));
            }

            if (stores.HaulOf(cart.Id) != null)
            {
                BeginHandling(fleet, cart);
            }
            else
            {
                cart.Activity = CartActivity.WaitsForRoom;
            }

            return true;
        }

        if (cart.At == deal.Place)
        {
            if (WaitsAtPost(deal) is not GoodAmount waits)
            {
                // All of this round is there or on other Carts: what it is for will lie here soon.
                cart.Activity = CartActivity.WaitsForGoods;
                return deal is { IsReady: true, Fetches: not null } && LacksOf(deal) == 0;
            }

            cart.Activity = CartActivity.WaitsForRoom;
            EntityId home = NearestDepotWhere(fleet, cart, at => RoomToBring(at.Building, waits.Good) > 0);
            if (home.IsNone || stores.Reserve(cart.Id, waits.Good, cart.At, home, SimMath.Min(RoomToBring(home, waits.Good), SimMath.Min(fleet.Rules.Capacity, waits.Amount)), outOf: StoreRole.Guests) == 0)
            {
                return true;
            }

            BeginHandling(fleet, cart);
            return true;
        }

        if (stores.At(cart.At) is not { Depot: not null } || IsAbroad(cart) || LacksOf(deal) is not (> 0 and int lacks))
        {
            return false;
        }

        int most = SimMath.Min(fleet.Rules.Capacity, lacks);
        int lies = SimMath.Min(most, stores.FetchableAt(cart.At, deal.Brings.Good));
        cart.Filling += CartLookTicks * TickRate.TickSeconds;
        if (lies == 0 || (lies < most && cart.Filling < fleet.Rules.FillSeconds))
        {
            cart.Activity = CartActivity.WaitsForGoods;
            return lies > 0;
        }

        int fits = deal.Fetches == null ? SimMath.Min(lies, RoomToBring(deal.Place, deal.Brings.Good)) : lies;
        if (stores.Reserve(cart.Id, deal.Brings.Good, cart.At, deal.Place, fits, into: IntoAt(deal)) == 0)
        {
            cart.Activity = CartActivity.WaitsForRoom;
            return true;
        }

        BeginHandling(fleet, cart);
        return true;
    }

    private static StoreRole IntoAt(DealState deal) => deal.Fetches != null ? StoreRole.Guests : StoreRole.Depot;

    /// <summary>Where <paramref name="cart"/> goes next for <paramref name="deal"/>; none when it stays. What it has to bring home goes where any load goes.</summary>
    private EntityId NextGoalFor(CartFleet fleet, CartState cart, DealState deal)
    {
        if (cart.Load is GoodAmount load)
        {
            return IsInbound(deal, cart) && IsOpenForGoods(deal.Place) ? deal.Place : NearestDepotFor(fleet, cart, load.Good);
        }

        if (LacksOf(deal) > 0)
        {
            EntityId source = NearestDepotWhere(fleet, cart, at => _stores!.FetchableAt(at.Building, deal.Brings.Good) > 0);
            if (!source.IsNone)
            {
                return source;
            }
        }

        return WaitsAtPost(deal) != null ? deal.Place : IsAbroad(cart) ? NearestDepotWhere(fleet, cart, _ => true) : EntityId.None;
    }

    /// <summary>The HQ or Depot of its Side nearest to <paramref name="cart"/> by road, among those <paramref name="isFit"/> says yes to; none when its road leads to none of them, and then it says so.</summary>
    private EntityId NearestDepotWhere(CartFleet fleet, CartState cart, System.Func<BuildingStores, bool> isFit)
    {
        EntityId nearest = cart.At.IsNone || !_buildingsById.ContainsKey(cart.At) ? QuickestDepotFor(fleet, cart, isFit, out bool hasAny) : NearestDepotByRoad(fleet, cart.Side, ClosedTo(cart), cart.At, isFit, out hasAny);
        cart.Activity = nearest.IsNone && hasAny ? CartActivity.NoRoad : cart.Activity;
        return nearest;
    }

    /// <summary>The HQ or Depot of <paramref name="side"/> with the shortest way for Carts from the yard of <paramref name="from"/>; the first of equally near ones, none without any.</summary>
    private EntityId NearestDepotByRoad(CartFleet fleet, SideId side, ushort closed, EntityId from, System.Func<BuildingStores, bool> isFit, out bool hasAny)
    {
        EntityId nearest = EntityId.None;
        int shortest = int.MaxValue;
        hasAny = false;
        foreach (BuildingStores at in fleet.Stores.Buildings)
        {
            if (at.Side != side || at.Depot == null || !IsOpenForGoods(at.Building) || !isFit(at))
            {
                continue;
            }

            hasAny = true;
            int length = at.Building == from ? 0 : CartWay(fleet, closed, from, at.Building)?.Length ?? int.MaxValue;
            if (length < shortest)
            {
                (nearest, shortest) = (at.Building, length);
            }
        }

        return nearest;
    }

    /// <summary><paramref name="cart"/> took <paramref name="haul"/> on or put it down: the deal it drives for counts that.</summary>
    private void NoteHandled(CartState cart, Haul haul, bool isLoaded)
    {
        if (_offers?.DealOf(cart.Line) is not DealState deal)
        {
            return;
        }

        if (isLoaded && haul is { FromRole: StoreRole.Guests } && haul.From == deal.Place)
        {
            bool isOwn = haul.Good == deal.Brings.Good;
            deal.ToReturn -= isOwn ? haul.Amount : 0;
            deal.Bought -= isOwn ? 0 : haul.Amount;
        }
        else if (!isLoaded && haul.To == deal.Place && deal.End == null)
        {
            deal.Brought += haul.Amount;
        }

        if (deal.End == null)
        {
            Progress(_offers, deal);
        }
    }

    /// <summary>Gives each deal the Carts it has work for, before the lines get theirs. When none is free one with nothing on it leaves its line for as long as it is needed.</summary>
    private void TickDealCarts(CartFleet fleet)
    {
        if (_offers is not { Deals.Count: > 0 } book || _tick % CartLookTicks != 0)
        {
            return;
        }

        foreach (DealState deal in book.Deals)
        {
            List<CartState> carts = CartsOn(deal);
            int busy = 0;
            foreach (CartState cart in carts)
            {
                busy += cart.Load != null || cart.Handling > 0f ? 1 : 0;
            }

            int work = LacksOf(deal) + (WaitsAtPost(deal)?.Amount ?? 0);
            int wanted = SimMath.Min(Mode.Offers!.MostCarts, busy + ((work + fleet.Rules.Capacity - 1) / fleet.Rules.Capacity));
            System.Numerics.Vector3 start = _buildingsById.TryGetValue(deal.Place, out BuildingState? place) ? place.Position : default;
            for (int count = carts.Count; count < wanted && CartFor(fleet, deal.Driver, start, isBorrowed: false) is CartState cart; count++)
            {
                (cart.Line, cart.LookAgainAt) = (deal.Id, _tick);
                carts.Add(cart);
            }

            if (carts.Count == 0 && wanted > 0 && CartFor(fleet, deal.Driver, start, isBorrowed: true) is CartState borrowed)
            {
                (borrowed.Line, borrowed.LookAgainAt) = (deal.Id, _tick);
            }

            // Nothing to do until the other side has its part ready: they may work at home meanwhile.
            foreach (CartState cart in wanted == 0 ? carts : [])
            {
                cart.Line = cart is { Load: null, Handling: <= 0f } && !cart.At.IsNone && !IsAbroad(cart) ? EntityId.None : cart.Line;
            }
        }
    }

    private CartState? CartFor(CartFleet fleet, SideId side, System.Numerics.Vector3 start, bool isBorrowed)
    {
        CartState? nearest = null;
        float closest = float.PositiveInfinity;
        foreach (CartState cart in fleet.Carts)
        {
            bool isFit = cart is { IsBroken: false, Load: null, Handling: <= 0f } && cart.Side == side && (isBorrowed ? fleet.LineOf(cart.Line) != null : cart.Line.IsNone);
            if (isFit && UnitMover.FlatDistance(cart.Position, start) is float distance && distance < closest)
            {
                (nearest, closest) = (cart, distance);
            }
        }

        return nearest;
    }
}
