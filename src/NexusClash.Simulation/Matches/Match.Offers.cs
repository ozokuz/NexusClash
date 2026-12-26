using System;
using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Offers between two Sides in a Match mode with <see cref="OffersRecord"/> (ADR 0034): this for that, yes or no, and a time limit. A yes
/// begins a deal over Goods (Match.Deals.cs), a lodging (Match.Lodgings.cs), or both. Whatever both have to know is on the offer; no answer
/// tells more of what the other has than whether it can keep what it promised.
/// </summary>
public sealed partial class Match
{
    /// <summary>How often offers and deals are looked at, in ticks.</summary>
    private const int OfferLookTicks = 15;

    private readonly OfferBook? _offers;

    /// <summary>Every offer, deal and lodging; null in a mode without any.</summary>
    internal OfferBook? Dealings => _offers;

    private OfferBook? CreateOffers() => Mode.Offers != null && _stores != null && _fleet != null ? new OfferBook(_sides.Count) : null;

    private void TickOffers()
    {
        if (_offers is not OfferBook book || _tick % OfferLookTicks != 0)
        {
            return;
        }

        foreach (OfferCard card in book.Cards.ToArray())
        {
            if (FateOf(card) is OfferEnd end)
            {
                EndOffer(book, card, end);
            }
        }

        TickDeals(book);
        TickLodgings(book);
    }

    private OrderOutcome SubmitOfferOrder(SideId side, MatchOrder order, OrderTag tag)
    {
        if (_offers is not OfferBook book || Mode.Offers is not OffersRecord rules)
        {
            return OrderOutcome.Refuse(tag, order.Kind, OrderRejection.InvalidOrder);
        }

        EntityId created = default;
        OrderRejection rejection = order.Kind switch
        {
            MatchOrderKind.MakeOffer => MakeOffer(book, rules, side, order.Offer, out created),
            MatchOrderKind.EndDeal => EndDeal(book, side, order.Target),
            MatchOrderKind.MuteOffers => MuteOffers(book, side, order.OffersFrom, order.IsMuting),
            _ => AnswerOffer(book, side, order),
        };
        return OrderOutcome.Of(tag, order.Kind, rejection, created);
    }

    private OrderRejection MakeOffer(OfferBook book, OffersRecord rules, SideId from, OfferTerms? terms, out EntityId created)
    {
        created = default;
        if (terms == null || !IsProperOffer(rules, from, terms))
        {
            return OrderRejection.InvalidOrder;
        }

        if (terms.IsPromise && LearnedEffect<PromiseGoods>(from) == null)
        {
            return OrderRejection.NeedsTechnology;
        }

        if (IsOutOfPlay(terms.To) || book.Of(terms.To, from).IsMuted)
        {
            return OrderRejection.TakesNoOffers;
        }

        if (book.Cards.Exists(card => card.From == from && card.Terms.To == terms.To))
        {
            return OrderRejection.OfferIsOpen;
        }

        OrderRejection rejection = CanKeep(book, rules, from, from, terms);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        OfferCard made = new(AllocateId(), from, terms, _tick + (rules.AnswerSeconds * TickRate.TicksPerSecond));
        book.Cards.Add(made);
        created = made.Id;
        _tickEvents.Add(new OfferMade(_tick, terms.To, HqPlaceOf(terms.To), made.Id, from));
        return OrderRejection.None;
    }

    private OrderRejection AnswerOffer(OfferBook book, SideId side, MatchOrder order)
    {
        bool isOwn = order.Kind == MatchOrderKind.WithdrawOffer;
        if (book.Cards.Find(card => card.Id == order.Target && (isOwn ? card.From == side : card.Terms.To == side)) is not OfferCard card)
        {
            return OrderRejection.OfferIsGone;
        }

        if (order.Kind != MatchOrderKind.AcceptOffer)
        {
            EndOffer(book, card, isOwn ? OfferEnd.Withdrawn : OfferEnd.Refused);
            return OrderRejection.None;
        }

        // An offer nobody made comes from an event that needs help (Match.EventHelp.cs).
        if (card.From is not SideId from)
        {
            return AcceptEvent(book, card, side);
        }

        OffersRecord rules = Mode.Offers!;
        OrderRejection rejection = CanKeep(book, rules, side, from, card.Terms);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (CanKeep(book, rules, from, from, card.Terms) != OrderRejection.None)
        {
            EndOffer(book, card, OfferEnd.CannotBeKept);
            return OrderRejection.CannotBeKept;
        }

        if (card.Terms.SharedChoice is (DefinitionId choice, EntityId glade))
        {
            ShareChoice(from, side, choice, glade);
        }

        TakePromises(from, card.Terms);
        BeginDeal(book, rules, from, card.Terms, BeginLodging(book, from, card.Terms));
        NoteAgreed(from, side);
        EndOffer(book, card, OfferEnd.Accepted);
        return OrderRejection.None;
    }

    private OrderRejection MuteOffers(OfferBook book, SideId side, SideId other, bool isMuting)
    {
        if (!IsTradePartner(side, other))
        {
            return OrderRejection.InvalidOrder;
        }

        SideTies ties = book.Of(side, other);
        if (ties.IsMuted == isMuting)
        {
            return OrderRejection.AlreadySet;
        }

        ties.IsMuted = isMuting;
        foreach (OfferCard card in isMuting ? book.Cards.FindAll(card => card.From == other && card.Terms.To == side) : [])
        {
            EndOffer(book, card, OfferEnd.Muted);
        }

        return OrderRejection.None;
    }

    private void EndOffer(OfferBook book, OfferCard card, OfferEnd end)
    {
        book.Cards.Remove(card);
        if (card.From is SideId from)
        {
            _tickEvents.Add(new OfferEnded(_tick, from, HqPlaceOf(from), card.Id, card.Terms.To, end));
        }

        // Whoever answered knows; the others hear why the card is gone.
        if (end is not (OfferEnd.Accepted or OfferEnd.Refused or OfferEnd.Muted) && card.From is SideId other)
        {
            _tickEvents.Add(new OfferEnded(_tick, card.Terms.To, HqPlaceOf(card.Terms.To), card.Id, other, end));
        }
    }

    /// <summary>Why <paramref name="side"/> can't say yes to <paramref name="card"/> as things are; none when it can.</summary>
    internal OrderRejection CanAccept(OfferCard card, SideId side) =>
        card.From is SideId from ? CanKeep(_offers!, Mode.Offers!, side, from, card.Terms) : CheckHelp(side, card.Terms.Asks);

    /// <summary>What ends <paramref name="card"/> without an answer now; null while it stays open. That the one it is for can't keep it isn't said: that one finds out by its yes.</summary>
    private OfferEnd? FateOf(OfferCard card)
    {
        bool isForStorm = OfferTerms.PlacesIn(card.Terms.Gives) + OfferTerms.PlacesIn(card.Terms.Asks) > 0;
        return _tick >= card.EndsAt ? OfferEnd.Lapsed
            : isForStorm && IsStormOn ? OfferEnd.StormBegan
            : IsOutOfPlay(card.Terms.To) || (card.From is SideId from && (IsOutOfPlay(from) || CanKeep(_offers!, Mode.Offers!, from, from, card.Terms) != OrderRejection.None)) ? OfferEnd.CannotBeKept
            : HelpFate(card);
    }

    private bool IsTradePartner(SideId side, SideId other) => side != other && other != SideId.Neutral && Contains(_sides, other) && !IsBranch(other);

    /// <summary>True for an offer that says something the rules know: one Good on each side at most, and no Good for itself; places on one side at most, and those only once. A promise is one Good for more than one piece of another, once.</summary>
    private bool IsProperOffer(OffersRecord rules, SideId from, OfferTerms terms)
    {
        if (!IsTradePartner(from, terms.To) || terms.Times < 1 || terms.Times > rules.MostTimes || !Enum.IsDefined(terms.Risk) || terms.Gives.Count + terms.Asks.Count == 0)
        {
            return false;
        }

        if (terms.Port is SideId host && (!CanMeetAtPort(terms) || host == terms.To || !IsTradePartner(from, host)))
        {
            return false;
        }

        if (terms.IsPromise && (terms.Times != 1 || _weather == null || terms.Gives.Count != 1 || terms.Asks.Count != 1 || OfferTerms.GoodOf(terms.Gives) == null || OfferTerms.GoodOf(terms.Asks) is not { Amount: > 1 }))
        {
            return false;
        }

        List<DefinitionId> goods = [];
        int places = 0;
        int shares = 0;
        foreach (ValueList<OfferItem> items in new[] { terms.Gives, terms.Asks })
        {
            int goodsHere = 0;
            foreach (OfferItem item in items)
            {
                bool isProper = item.Kind switch
                {
                    OfferItemKind.Goods => item.Good is DefinitionId good && _stores!.Has(good) && item.Amount >= 1 && item.Amount <= rules.MostGoods && goodsHere++ == 0,
                    OfferItemKind.Shelter => _weather != null && item.Good == null && item.Amount is >= 1 and <= byte.MaxValue && terms.Times == 1 && places++ == 0,
                    OfferItemKind.SharedChoice => _glades.Count > 0 && item is { Good: not null, Amount: >= 1 } && terms.Times == 1 && shares++ == 0,
                    OfferItemKind.Help => item.Good == null && AskerOf(new EntityId(item.Amount)) != null && terms.Times == 1,
                    _ => false,
                };
                if (!isProper || (item.Good is DefinitionId named && goods.Contains(named)))
                {
                    return false;
                }

                goods.AddRange(item.Good is DefinitionId one ? [one] : []);
            }
        }

        return true;
    }

    /// <summary>Why <paramref name="side"/> can't keep its part of what <paramref name="from"/> offers in <paramref name="terms"/> as things are; none when it can.</summary>
    private OrderRejection CanKeep(OfferBook book, OffersRecord rules, SideId side, SideId from, OfferTerms terms)
    {
        ValueList<OfferItem> own = side == from ? terms.Gives : terms.Asks;
        SideId other = side == from ? terms.To : from;
        if (OfferTerms.PlacesIn(terms.Gives) + OfferTerms.PlacesIn(terms.Asks) > 0)
        {
            if (IsStormOn || (PhaseFor(side) != WeatherPhase.Omen && PhaseFor(other) != WeatherPhase.Omen))
            {
                return OrderRejection.OnlyInOmen;
            }

            if (OfferTerms.PlacesIn(own) is > 0 and int places && FindRooms(side, other, places) == null)
            {
                return OrderRejection.TooFewPlaces;
            }
        }

        if (terms.SharedChoice is (DefinitionId choice, EntityId glade) && CheckShare(side, other, choice, glade) is not OrderRejection.None and OrderRejection unshared)
        {
            return unshared;
        }

        if (CheckHelp(side, own) is not OrderRejection.None and OrderRejection noHelp)
        {
            return noHelp;
        }

        GoodAmount? gives = OfferTerms.GoodOf(terms.Gives);
        GoodAmount? asks = OfferTerms.GoodOf(terms.Asks);
        if (gives == null && asks == null)
        {
            return OrderRejection.None;
        }

        if (book.Deals.FindAll(deal => deal.End == null && (deal.IsAtPort ? deal.Driver == side : deal.Has(side))).Count >= rules.MostDeals)
        {
            return OrderRejection.TooManyDeals;
        }

        if (terms.IsPromise && IsStormOn)
        {
            return OrderRejection.OnlyInTheCalm;
        }

        if (terms.IsPromise && Distrusts(terms.To, from))
        {
            return OrderRejection.WordIsBroken;
        }

        // What somebody promises it needn't have yet, and who pays for it only the first part.
        if (OfferTerms.GoodOf(own) is GoodAmount due && !(terms.IsPromise && side == from)
            && Goods.Available(side, GoodsContext.SideWide, due.Good) < (terms.IsPromise ? AdvanceOf(from, due) : due.Amount))
        {
            return OrderRejection.LacksOffered;
        }

        if (PortFor(from, terms) != null)
        {
            return HasCart(side) ? OrderRejection.None : OrderRejection.HasNoCart;
        }

        if (terms.Port != null)
        {
            return OrderRejection.NoRoadBetween;
        }

        if (RoutePlanOf(from, terms) is not (SideId driver, EntityId place))
        {
            return OrderRejection.NeedsMarketPost;
        }

        return driver != side ? OrderRejection.None
            : !HasCart(side) ? OrderRejection.HasNoCart
            : !HasRoadTo(side, place) ? OrderRejection.NoRoadBetween
            : OrderRejection.None;
    }

    /// <summary>Whose Carts drive for a deal on <paramref name="terms"/>, and where to; null when nobody's do (<see cref="OfferTerms.DriverFrom"/>).</summary>
    private (SideId Driver, EntityId Place)? RoutePlanOf(SideId from, OfferTerms terms) => terms.DriverFrom(from, HasMarketPost) is not SideId driver ? null
        : (driver, NearestPlaceFor(driver, driver == from ? terms.To : from, forTrade: OfferTerms.GoodOf(terms.Gives) != null && OfferTerms.GoodOf(terms.Asks) != null));

    /// <summary>The Market Post of <paramref name="host"/>, or its Depot, nearest to the HQ of <paramref name="driver"/>, one with a road between before any without; none when it has none.</summary>
    private EntityId NearestPlaceFor(SideId driver, SideId host, bool forTrade)
    {
        EntityId nearest = EntityId.None;
        float closest = float.PositiveInfinity;
        bool hasRoad = false;
        System.Numerics.Vector3 start = HqPlaceOf(driver);
        foreach (BuildingStores at in _stores!.Buildings)
        {
            if (at.Side != host || (forTrade ? at.Counter == null : at.Depot == null) || !IsOpenForDeals(at.Building))
            {
                continue;
            }

            bool isJoined = HasRoadTo(driver, at.Building);
            float distance = UnitMover.FlatDistance(at.Position, start);
            if ((isJoined && !hasRoad) || (isJoined == hasRoad && distance < closest))
            {
                (nearest, closest, hasRoad) = (at.Building, distance, isJoined);
            }
        }

        return nearest;
    }

    /// <summary>True when a road leads from an HQ or Depot of <paramref name="side"/> to <paramref name="place"/>. The gates of whose place that is open for its Carts.</summary>
    private bool HasRoadTo(SideId side, EntityId place)
    {
        ushort closed = _buildingsById.TryGetValue(place, out BuildingState? goal) ? OpenedBy(ClosedTo(side), goal.Side) : ClosedTo(side);
        foreach (BuildingStores at in _stores!.Buildings)
        {
            if (at.Side == side && at.Depot != null && CartWay(_fleet!, closed, at.Building, place) != null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whose Carts would drive for <paramref name="card"/>; null for one without Goods, or while neither has a Market Post for it.</summary>
    internal SideId? DriverOf(OfferCard card) => card.From is SideId from ? card.Terms.DriverFrom(from, HasMarketPost) : null;

    /// <summary>True when <paramref name="side"/> has a Market Post that is open for Carts.</summary>
    internal bool HasMarketPost(SideId side)
    {
        foreach (BuildingStores at in _stores?.Buildings ?? [])
        {
            if (at.Side == side && at.Counter != null && IsOpenForDeals(at.Building))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when <paramref name="other"/> robbed a deal of <paramref name="side"/>'s so lately that it minds.</summary>
    internal bool BearsGrudge(SideId side, SideId other) =>
        _offers?.Of(side, other).RobbedAt is >= 0 and long at && _tick - at < (long)Mode.Offers!.GrudgeSeconds * TickRate.TicksPerSecond;

    private bool HasCart(SideId side)
    {
        foreach (Carts.CartState cart in _fleet!.Carts)
        {
            if (cart.Side == side)
            {
                return true;
            }
        }

        return false;
    }

    private void WalkOffers(IStateWalker walker) => _offers?.Walk(walker);
}
