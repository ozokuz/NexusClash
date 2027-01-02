using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Auction House of a mode that has one (<see cref="PatentsRecord"/>). It sells one lot after the other at known times. Which Patent comes is drawn from
/// <see cref="EventRandom"/> when it is announced and never before. Bids are open and rise by steps; a leader keeps its Credits until the lot is sold, but they are spoken for
/// (<see cref="SpendableOf"/>), so its Worth and the price of its Shares don't move for a bid that is topped a second later. A mode without a House holds and walks none of this.
/// </summary>
public sealed partial class Match
{
    private AuctionHouse? _auctionHouse;

    private PatentsRecord? PatentRules => Mode.Economy?.Patents;

    /// <summary>The Auction House with its lots and who owns which Patent; null in a mode without Patents.</summary>
    public AuctionHouse? AuctionHouse => _auctionHouse;

    /// <summary>What a bid has to be now; nothing while there is no auction.</summary>
    public Credits NextBid => _auctionHouse?.Current is Auction auction ? auction.Bid + Credits.Of(PatentRules!.BidStep) : default;

    private void OpenAuctionHouse() => _auctionHouse = PatentRules != null ? new AuctionHouse() : null;

    /// <summary>The Credits <paramref name="side"/> has for anything it chooses to pay, before any Debt: those it bid for the lot it leads or at a Map event are spoken for.</summary>
    private Credits SpendableOf(SideId side) => BooksOf(side)!.Credits - BidOf(side) - PromisedAtEvent(side);

    /// <summary>What <paramref name="side"/>, or the owner whose purse it uses, bid for the lot it leads; nothing when it leads none.</summary>
    internal Credits BidOf(SideId side) => _auctionHouse?.Current is { Leader: SideId leader } auction && leader == OwnerOf(side) ? auction.Bid : default;

    private OrderOutcome SubmitBid(SideId issuer, MatchOrder order, OrderTag tag) =>
        OrderOutcome.Of(tag, order.Kind, _auctionHouse is AuctionHouse house ? Bid(house, issuer, order.Target, order.Price) : OrderRejection.InvalidOrder);

    /// <summary>
    /// <paramref name="side"/> bids <paramref name="amount"/>, which is what the lot asked for when it looked. If somebody was faster in the same tick it is refused rather than made to pay more.
    /// Partners don't bid against each other: half of what they add would go to their rivals.
    /// </summary>
    private OrderRejection Bid(AuctionHouse house, SideId side, EntityId id, Credits amount)
    {
        if (house.Current is not Auction auction || auction.Id != id)
        {
            return OrderRejection.AuctionOver;
        }

        if (auction.Leader is SideId leader && AreAllies(leader, side))
        {
            return OrderRejection.AlreadyLeading;
        }

        if (amount != NextBid)
        {
            return OrderRejection.Outbid;
        }

        OrderRejection rejection = CheckPay(side, amount);
        if (rejection == OrderRejection.None)
        {
            house.Current = auction with { Leader = side, Bid = amount, EndsAt = SimMath.Max(auction.EndsAt, _tick + TicksOf(PatentRules!.BidSeconds)) };
        }

        return rejection;
    }

    /// <summary>Sells the lot whose time is up and puts the next one that is due under the hammer.</summary>
    private void TickAuctions()
    {
        if (_auctionHouse is not AuctionHouse house || _outcome.IsOver)
        {
            return;
        }

        if (house.LotsAnnounced == 0)
        {
            AnnounceLots(house);
        }

        if (house.Current is Auction auction && _tick + 1 >= auction.EndsAt)
        {
            house.Current = null;
            SellLot(house, auction);
            AnnounceLots(house);
        }

        while (house.Current == null && house.Upcoming.Count > 0 && house.Upcoming[0].OpensAt <= _tick)
        {
            UpcomingLot lot = house.Upcoming[0];
            house.MutableUpcoming.RemoveAt(0);
            if (lot.Kind != LotKind.Patent || lot.Patent != null)
            {
                house.Current = new Auction(AllocateId(), lot.Kind, lot.Patent, _tick + TicksOf(PatentRules!.OpenSeconds));
                _tickEvents.Add(new AuctionOpened(_tick, SideId.Neutral, Vector3.Zero, lot.Kind, lot.Patent));
            }

            AnnounceLots(house);
        }
    }

    /// <summary>Announces the lots of the next time once all those of the last one have come up, and draws a Patent for each that has none.</summary>
    private void AnnounceLots(AuctionHouse house)
    {
        ValueList<LotRecord> lots = PatentRules!.Lots;
        while (house.LotsAnnounced < lots.Count)
        {
            LotRecord next = lots[house.LotsAnnounced];
            long opensAt = TicksOf(next.AtSeconds);
            if (house.Upcoming.Count > 0 && house.Upcoming[^1].OpensAt is long last && last > _tick && last != opensAt)
            {
                break;
            }

            if (next.Kind == LotKind.Claim && LandRules == null)
            {
                house.SkipLot();
                continue;
            }

            house.Announce(new UpcomingLot(next.Kind, null, opensAt));
        }

        for (int i = 0; i < house.Upcoming.Count; i++)
        {
            if (house.Upcoming[i] is { Kind: LotKind.Patent, Patent: null } lot && DrawPatent(house) is DefinitionId drawn)
            {
                house.MutableUpcoming[i] = lot with { Patent = drawn };
            }
        }
    }

    /// <summary>A Patent nobody has, that isn't up or announced and that somebody here could use; null when there is none left.</summary>
    private DefinitionId? DrawPatent(AuctionHouse house)
    {
        DefinitionId[] left =
        [
            .. PatentRules!.Catalogue.Where(card => IsFree(house, card)).Select(card => card.Id),
        ];
        return left.Length > 0 ? EventRandom.Pick(left) : null;
    }

    private bool IsFree(AuctionHouse house, CardRecord card) =>
        IsOfUse(card) && house.Current?.Patent != card.Id && house.Patents.All(held => held.Patent != card.Id) && house.Upcoming.All(lot => lot.Patent != card.Id);

    /// <summary>
    /// The leader pays what it bid, whether or not it still has it, and gets the lot. Part of the bid goes evenly to those who didn't win: the rivals of the winner that have a purse of
    /// their own and are still in the match. Neither its Branches, which share its purse, nor its partners get any, or some of the bid would come back to those who bid it.
    /// </summary>
    private void SellLot(AuctionHouse house, Auction auction)
    {
        if (auction.Kind == LotKind.ComingDeposit)
        {
            SettleComing(auction.Leader);
        }

        if (auction.Leader is not SideId winner)
        {
            return;
        }

        BooksOf(winner)!.Owe(auction.Bid);
        SideId[] losers = [.. _sides.Where(side => !IsBranch(side) && !IsOutOfPlay(side) && !AreAllies(side, winner))];
        Credits share = losers.Length > 0 ? new Credits(auction.Bid.Hundredths * PatentRules!.LosersPerMille / 1000 / losers.Length) : default;
        foreach (SideId loser in losers)
        {
            BooksOf(loser)!.Receive(share);
        }

        if (auction is { Kind: LotKind.Patent, Patent: DefinitionId patent })
        {
            GivePatent(house, patent, winner);
        }
        else if (auction.Kind == LotKind.Claim)
        {
            LandOf(winner)?.AddClaims(1);
        }

        _ticker!.Add(new LotSold(_tick, winner, auction.Kind, auction.Patent, auction.Bid));
        _tickEvents.Add(new AuctionClosed(_tick, winner, Vector3.Zero, auction.Kind, auction.Patent, auction.Bid, share));
    }

    /// <summary>The bid of a Side of <paramref name="group"/> falls, as it is bought or out. What was bid before it is forgotten, so the others get time to begin again.</summary>
    private void DropBidOf(List<SideId> group)
    {
        if (_auctionHouse is { Current: { Leader: SideId leader } auction } house && group.Contains(leader))
        {
            house.Current = auction with { Leader = null, Bid = default, EndsAt = SimMath.Max(auction.EndsAt, _tick + TicksOf(PatentRules!.OpenSeconds)) };
        }
    }
}
