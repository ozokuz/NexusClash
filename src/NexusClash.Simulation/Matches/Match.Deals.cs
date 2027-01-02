using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Statecraft;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Deals over Goods (<see cref="DealState"/>). At a Market Post its Side has its part of a round on the counter before the first Cart of the
/// other loads, and both parts change hands at once when the other is there too, so whenever a deal ends each still has its own Goods or has
/// been paid. What the Carts do is in Match.DealTrips.cs.
/// </summary>
public sealed partial class Match
{
    private int PatienceTicks => Mode.Offers!.PatienceSeconds * TickRate.TicksPerSecond;

    private void BeginDeal(OfferBook book, OffersRecord rules, SideId from, OfferTerms terms, EntityId lodging)
    {
        GoodAmount? gives = OfferTerms.GoodOf(terms.Gives);
        GoodAmount? asks = OfferTerms.GoodOf(terms.Asks);
        if (PortFor(from, terms) is PortState port)
        {
            BeginPortDeals(book, port, from, terms);
            return;
        }

        if (RoutePlanOf(from, terms) is not (SideId driver, EntityId place) || (gives ?? asks) == null)
        {
            return;
        }

        (GoodAmount? brings, GoodAmount? fetches) = driver == from ? (gives, asks) : (asks, gives);
        SideId host = driver == from ? terms.To : from;
        DealState deal = new(AllocateId(), driver, host, place, brings!.Value, fetches, terms.Times, terms.Risk, rules.PatienceSeconds * TickRate.TicksPerSecond) { Lodging = lodging };
        if (terms.IsPromise)
        {
            deal.Promise(from, AdvanceOf(from, asks!.Value));
        }

        book.Deals.Add(deal);
        SizeCounter(book, place);
    }

    /// <summary>What every deal at <paramref name="place"/> still needs of its Side is what haulers bring to its counter; whatever is there for a deal that is off goes back.</summary>
    private void SizeCounter(OfferBook book, EntityId place)
    {
        if (_stores!.At(place) is not { Counter: GoodsStore counter } at)
        {
            return;
        }

        List<GoodAmount> due = [];
        foreach (DealState deal in book.Deals)
        {
            if (deal.Place == place && deal is { End: null, IsAtPort: false, Fetches: GoodAmount part })
            {
                due.Add(part with { Amount = (deal.TakesMore ? part.Amount : 0) + deal.Owed });
            }
        }

        Spill(_stores.SetDue(at, counter, [.. due]), at.Position);
    }

    private void TickDeals(OfferBook book)
    {
        foreach (DealState deal in book.Deals.ToArray())
        {
            if (deal.End == null)
            {
                TickDeal(book, deal);
            }
            else if (deal.Patience > 0 && !IsStormOn)
            {
                deal.Patience -= OfferLookTicks;
            }

            if (deal is { End: not null, Bought: 0, ToReturn: 0 } && (deal.Patience <= 0 || !HasCartsOut(deal)))
            {
                book.Deals.Remove(deal);
                foreach (CartState cart in CartsOn(deal))
                {
                    cart.Line = EntityId.None;
                }

                StopCartsAtShutCells();
            }
        }
    }

    private void TickDeal(OfferBook book, DealState deal)
    {
        if (IsOutOfPlay(deal.Driver) || IsOutOfPlay(deal.Host))
        {
            CallOff(book, deal, DealEnd.SideOut, null);
            return;
        }

        if (IsStormOn && deal is { PromisedBy: not null, TakesMore: true })
        {
            CallOff(book, deal, DealEnd.Late, LateIn(book, deal));
            return;
        }

        LocalStores stores = _stores!;
        bool isPaused = IsStormOn || IsBellOn(deal.Driver) || IsBellOn(deal.Host) || (_buildingsById.TryGetValue(deal.Place, out BuildingState? place) && place.IsShut);
        if (!isPaused && !IsOpenForDeals(deal.Place) && !TryFindOtherPlace(deal))
        {
            CallOff(book, deal, DealEnd.PlaceLost, deal.IsAtPort ? null : deal.Host);
            return;
        }

        if (deal.IsAtPort)
        {
            TickPortDeal(book, deal, isPaused);
            return;
        }

        if (deal.Fetches is GoodAmount part)
        {
            if (deal.Owed > 0 && FreeOnCounter(book, deal.Place, part.Good) >= deal.Owed)
            {
                stores.HandOver(deal.Place, StoreRole.Counter, StoreRole.Guests, part.Good, deal.Owed);
                deal.Bought += deal.Owed;
                deal.Owed = 0;
                Progress(book, deal);
            }

            if (deal is { TakesMore: true, IsSetOut: false, Rest: 0 } && FreeOnCounter(book, deal.Place, part.Good) >= part.Amount)
            {
                deal.IsSetOut = true;
                Progress(book, deal);
            }
        }

        if (deal.Rest > 0)
        {
            PayAdvance(book, deal);
        }
        else if (deal.IsReady && deal.Brought + deal.Forgiven >= deal.Brings.Amount)
        {
            ChangeHands(deal);
            Progress(book, deal);
        }

        if (!deal.TakesMore && deal is { Bought: 0, Owed: 0 } && !HasLoadUnderWay(deal))
        {
            EndDeal(book, deal, DealEnd.Kept, null);
            return;
        }

        // Once the first part is paid, a promise has until the Storm.
        deal.Patience -= isPaused || deal is { PromisedBy: not null, Rest: 0, TakesMore: true } ? 0 : OfferLookTicks;
        if (deal.Patience <= 0)
        {
            RunOutOfPatience(book, deal);
        }
    }

    /// <summary>A round is over: each has what it was promised. In a deal over nothing in return the Goods lie in the Depot of the Host already.</summary>
    private void ChangeHands(DealState deal)
    {
        if (deal.Fetches is GoodAmount part)
        {
            _stores!.HandOver(deal.Place, StoreRole.Guests, StoreRole.OutTray, deal.Brings.Good, deal.Brought);
            _stores.HandOver(deal.Place, StoreRole.Counter, StoreRole.Guests, part.Good, part.Amount);
            deal.Bought += part.Amount;
            NoteTraded(deal.Driver, deal.Brings.Good);
            NoteTraded(deal.Host, part.Good);
        }

        deal.Brought = 0;
        deal.Forgiven = 0;
        deal.IsSetOut = false;
        deal.Rounds++;
    }

    /// <summary>How much of <paramref name="good"/> on the counter of <paramref name="place"/> isn't kept for a round yet.</summary>
    private int FreeOnCounter(OfferBook book, EntityId place, DefinitionId good)
    {
        int free = _stores!.HeldAt(place, StoreRole.Counter, good);
        foreach (DealState deal in book.Deals)
        {
            free -= deal.Place == place && deal.IsSetOut && deal.Fetches is GoodAmount part && part.Good == good ? part.Amount : 0;
        }

        return free;
    }

    /// <summary>Something happened for <paramref name="deal"/>: its patience starts anew.</summary>
    private void Progress(OfferBook book, DealState deal)
    {
        deal.Patience = PatienceTicks;
        SizeCounter(book, deal.Place);
    }

    /// <summary>Nothing happened for <paramref name="deal"/> for too long. When all has changed hands already, what still lies there stays the Driver's.</summary>
    private void RunOutOfPatience(OfferBook book, DealState deal)
    {
        if (deal.Rest > 0)
        {
            CallOff(book, deal, DealEnd.GoodsMissing, deal.OtherThan(deal.PromisedBy!.Value));
            return;
        }

        bool hostLacks = deal.Fetches != null && (deal.Owed > 0 || deal is { TakesMore: true, IsSetOut: false });
        if (!hostLacks && !deal.TakesMore)
        {
            EndDeal(book, deal, DealEnd.Kept, null);
            return;
        }

        bool driverLacks = !hostLacks && Goods.Available(deal.Driver, GoodsContext.SideWide, deal.Brings.Good) == 0 && !HasLoadUnderWay(deal);
        CallOff(book, deal, hostLacks || driverLacks ? DealEnd.GoodsMissing : DealEnd.NoCartCame, hostLacks ? deal.Host : deal.Driver);
    }

    /// <summary>Calls off deal or lodging <paramref name="id"/>. Goods and the places they pay for are one deal, so either names both.</summary>
    private OrderRejection EndDeal(OfferBook book, SideId side, EntityId id)
    {
        OrderRejection rejection = CanCallOff(side, id);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        LodgingState? lodging = book.LodgingOf(id);
        if ((lodging != null ? PaymentFor(book, lodging) : book.DealOf(id)) is { End: null } deal)
        {
            CallOff(book, deal, DealEnd.CalledOff, side);
        }
        else if (lodging != null)
        {
            EndLodging(lodging, DealEnd.CalledOff, side);
            book.Of(lodging.OtherThan(side), side).Broken += side == lodging.Host ? 1 : 0;
        }

        return OrderRejection.None;
    }

    /// <summary>
    /// Why <paramref name="side"/> can't call off deal or lodging <paramref name="id"/>; none when it can. A host can't take places back once the Storm began, nor any it was paid for.
    /// What was promised for places that were kept into the Storm is owed.
    /// </summary>
    internal OrderRejection CanCallOff(SideId side, EntityId id)
    {
        OfferBook book = _offers!;
        LodgingState? lodging = book.LodgingOf(id);
        DealState? deal = lodging != null ? PaymentFor(book, lodging) : book.DealOf(id);
        if (deal is not { End: null } && lodging == null)
        {
            return OrderRejection.DealIsOver;
        }

        lodging ??= book.LodgingOf(deal!.Lodging);
        if (deal is { End: null } ? !deal.Has(side) : side != lodging!.Host && side != lodging.Guest)
        {
            return OrderRejection.DealIsOver;
        }

        bool isHost = side == lodging?.Host;
        bool isPaid = lodging?.IsPaid == true || (deal != null && (deal.Rounds > 0 || (deal.Fetches == null && deal.Brought > 0)));
        return deal is { End: null, Lodging.IsNone: false } && (IsStormOn || lodging == null) ? OrderRejection.PaysForPlaces
            : isHost && isPaid ? OrderRejection.PaysForPlaces
            : isHost && IsStormOn ? OrderRejection.HasGuests
            : OrderRejection.None;
    }

    /// <summary>The deal over the Goods that <paramref name="lodging"/> is paid with while that runs; null for places given for nothing.</summary>
    private static DealState? PaymentFor(OfferBook book, LodgingState lodging) => book.Deals.Find(deal => deal.Lodging == lodging.Id && deal.End == null);

    /// <summary>
    /// <paramref name="deal"/> ends before all of it was done. The part of the Host goes back into its stores, Carts on their way there turn
    /// round with their load, and what the Driver brought already lies there until its Carts fetch it.
    /// </summary>
    private void CallOff(OfferBook book, DealState deal, DealEnd end, SideId? by)
    {
        bool isGift = deal.Fetches == null;
        deal.ToReturn += isGift ? 0 : deal.Brought;
        deal.Brought = 0;
        deal.Forgiven = 0;
        deal.IsSetOut = false;
        deal.Owed = 0;
        EndDeal(book, deal, end, by);
        if (!IsStormOn && book.LodgingOf(deal.Lodging) is LodgingState lodging)
        {
            EndLodging(lodging, end, by, isTold: true);
        }

        foreach (CartState cart in CartsOn(deal))
        {
            // One that fetches something from there carries on.
            if (cart.Load == null && _stores!.HaulOf(cart.Id) is Haul { FromRole: StoreRole.Guests })
            {
                continue;
            }

            if (_stores!.HaulOf(cart.Id) is Haul haul && haul.To == deal.Place)
            {
                _stores.Cancel(cart.Id);
                cart.Handling = 0f;
            }

            if (cart.Goal == deal.Place)
            {
                cart.Goal = EntityId.None;
                cart.NeedsRoute = true;
            }
        }

        if (deal.IsAtPort && book.DealOf(deal.Twin) is { End: null } twin)
        {
            CallOff(book, twin, end, by);
        }
    }

    private void EndDeal(OfferBook book, DealState deal, DealEnd end, SideId? by)
    {
        deal.Close(end, by);
        if (end == DealEnd.Kept && book.LodgingOf(deal.Lodging) is LodgingState lodging)
        {
            lodging.IsPaid = true;
        }

        deal.Patience = PatienceTicks;
        SizeCounter(book, deal.Place);
        if (end == DealEnd.Robbed)
        {
            StopCartsAtShutCells(); // The gates of the other are shut for them from now on.
        }

        foreach (SideId side in IsToldAlready(book, deal) ? [] : new[] { deal.Driver, deal.Host })
        {
            SideId other = deal.OtherThan(side);
            SideTies ties = book.Of(side, other);
            ties.Kept += end == DealEnd.Kept ? 1 : 0;
            if (end == DealEnd.Kept)
            {
                NoteDeed(side, DeedKind.TradeWith, what: (int)other + 1);
            }

            ties.Broken += by == other && end != DealEnd.SideOut ? 1 : 0;
            ties.RobbedAt = by == other && end == DealEnd.Robbed ? _tick : ties.RobbedAt;
            _tickEvents.Add(new DealEnded(_tick, side, HqPlaceOf(side), deal.Id, other, end, by));
        }
    }

    /// <summary>A deal with nothing in return goes on to another Depot of the Host when its own is gone.</summary>
    private bool TryFindOtherPlace(DealState deal)
    {
        EntityId other = deal.Fetches == null ? NearestPlaceFor(deal.Driver, deal.Host, forTrade: false) : EntityId.None;
        if (other.IsNone)
        {
            return false;
        }

        deal.Place = other;
        return true;
    }

    /// <summary><paramref name="building"/> leaves the match or has another owner: no deal goes on there.</summary>
    private void EndDealsAt(EntityId building)
    {
        foreach (DealState deal in _offers?.Deals.ToArray() ?? [])
        {
            if (deal.Place == building && deal is { End: null, Fetches: not null })
            {
                CallOff(_offers!, deal, DealEnd.PlaceLost, null);
            }
            else if (deal.Place == building && deal.Fetches == null)
            {
                deal.Place = EntityId.None; // Another Depot will do for a gift.
            }
        }
    }

    /// <summary><paramref name="building"/> is gone with everything in it: nothing lies there for anybody.</summary>
    private void ForgetGuestGoodsAt(EntityId building)
    {
        foreach (DealState deal in _offers?.Deals ?? [])
        {
            if (deal.Place == building)
            {
                (deal.Bought, deal.ToReturn) = (0, 0);
            }
        }
    }

    /// <summary>True while Goods lie at <paramref name="building"/> that a guest is still expected to fetch.</summary>
    internal bool HoldsGuestGoods(EntityId building) =>
        _offers?.Deals.Exists(deal => deal.Place == building && HoldsGuestGoods(deal)) == true;

    internal bool HoldsGuestGoods(DealState deal) => deal is { Patience: > 0, Fetches: not null } && deal.Brought + deal.Bought + deal.ToReturn > 0;

    /// <summary>
    /// <paramref name="robber"/> took something from the Market Post <paramref name="building"/>. That stops every deal there, and both sides of each
    /// remember who it was. What is gone of the Goods of guests is gone for them: the last to come finds less, but whoever loads already gets that.
    /// </summary>
    private void NoteMarketRobbed(EntityId building, SideId robber)
    {
        if (_offers is not OfferBook book || _stores!.At(building)?.Guests == null)
        {
            return;
        }

        foreach (DealState deal in book.Deals.ToArray())
        {
            if (deal.Place != building || deal.End != null)
            {
                continue;
            }

            bool isDriver = AreAllies(robber, deal.Driver);
            CallOff(book, deal, isDriver ? DealEnd.Robbed : DealEnd.PostRobbed, isDriver ? deal.Driver : robber);
            foreach (SideId side in robber == SideId.Neutral ? [] : isDriver ? new[] { deal.Host } : [deal.Host, deal.Driver])
            {
                book.Of(side, robber).RobbedAt = _tick;
            }
        }

        foreach (DefinitionId good in _stores.Goods)
        {
            int missing = -_stores.HeldAt(building, StoreRole.Guests, good);
            foreach (DealState deal in book.Deals)
            {
                missing += deal.Place != building ? 0 : (deal.Fetches?.Good == good ? deal.Bought : 0) + (deal.Brings.Good == good ? deal.ToReturn : 0);
            }

            for (int i = book.Deals.Count - 1; i >= 0 && missing > 0; i--)
            {
                DealState deal = book.Deals[i];
                if (deal.Place != building)
                {
                    continue;
                }

                int loading = LoadingAtPost(deal, good);
                int bought = deal.Fetches?.Good == good ? SimMath.Min(missing, deal.Bought - loading) : 0;
                deal.Bought -= bought;
                missing -= bought;
                int back = deal.Brings.Good == good ? SimMath.Min(missing, deal.ToReturn - loading) : 0;
                deal.ToReturn -= back;
                missing -= back;
            }
        }
    }

    /// <summary>
    /// <paramref name="amount"/> on <paramref name="cart"/> is lost, to <paramref name="by"/> if anybody. When that was the other side of its deal, the deal is over
    /// and nobody owes that Side anything for it; else the deal says who bears the loss.
    /// </summary>
    private void NoteLostOnTheWay(CartState cart, int amount, SideId? by)
    {
        if (_offers is not OfferBook book || cart.Load is not GoodAmount load || book.DealOf(cart.Line) is not { End: null } deal)
        {
            return;
        }

        if (by is SideId robber && AreAllies(robber, deal.Host))
        {
            CallOff(book, deal, DealEnd.Robbed, deal.Host);
        }
        else if (load.Good == deal.Brings.Good)
        {
            deal.Forgiven += deal.Risk == OfferRisk.Receiver ? amount : 0;
        }
        else if (deal is { Risk: OfferRisk.Sender, IsAtPort: false })
        {
            deal.Owed += amount;
            SizeCounter(book, deal.Place);
        }
    }

    /// <summary>Somebody of <paramref name="by"/> killed the puller of <paramref name="cart"/>. When the Cart is on a deal with that Side, the deal is over.</summary>
    private void NotePullerKilled(SideId? by, CartState? cart)
    {
        if (_offers is OfferBook book && by is SideId killer && cart != null && book.DealOf(cart.Line) is { End: null } deal
            && AreAllies(killer, deal.Host))
        {
            CallOff(book, deal, DealEnd.Robbed, deal.Host);
        }
    }
}
