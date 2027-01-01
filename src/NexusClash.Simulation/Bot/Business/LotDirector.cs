using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>What a Bot does at the Auction House: it bids up to what a lot is worth to it (<see cref="LotWorth"/>), keeps the Credits for that together beforehand, and trades licences.</summary>
internal sealed class LotDirector
{
    private readonly Delays<(EntityId Auction, long Bid)> _bids;
    private readonly Delays<DefinitionId> _licences;
    private double _saved;

    public LotDirector(MatchRandom random)
    {
        _bids = new Delays<(EntityId, long)>(random);
        _licences = new Delays<DefinitionId>(random);
    }

    /// <summary>Puts the Credits aside that it means to bid soon, before anything else is bought.</summary>
    public void Reserve(IDesk desk) => desk.PutAside += SimMath.Min(_saved, SimMath.Max(0d, desk.Cash));

    public void Tick(IDesk desk)
    {
        _saved = 0d;
        if (desk.Economy.Patents is not PatentsRecord rules || desk.View.AuctionHouse is not AuctionHouseView house)
        {
            return;
        }

        if (house.Current is AuctionView auction)
        {
            Bid(desk, rules, auction);
        }

        foreach (UpcomingLotView lot in house.Upcoming)
        {
            if (lot.SecondsToOpen <= desk.Rules.SaveForLotSeconds)
            {
                _saved = SimMath.Max(_saved, MostFor(desk, rules, lot.Kind, lot.Patent));
            }
        }

        foreach (PatentView patent in house.Patents)
        {
            TradeLicence(desk, rules, patent);
        }
    }

    private void Bid(IDesk desk, PatentsRecord rules, AuctionView auction)
    {
        if (auction.Leader is SideId leader && Ploys.HasOneTeam(desk.View, leader, desk.Seat))
        {
            return;
        }

        double most = MostFor(desk, rules, auction.Kind, auction.Patent);
        double next = BusinessWorld.ToDouble(auction.NextBid);
        if (next > most)
        {
            return;
        }

        _saved = most;
        // What is put aside may be for this very lot.
        if (next <= desk.BasePurse + SimMath.Min(desk.PutAside, most)
            && _bids.IsDue((auction.Id, auction.NextBid.Hundredths), desk.Seconds, desk.Rules.AnswerLeastSeconds, desk.Rules.AnswerMostSeconds))
        {
            desk.Does(MatchOrder.Bid(desk.Seat, auction.Id, auction.NextBid));
        }
    }

    /// <summary>The most it bids: what the lot is worth to it, less because part of the bid goes to its rivals, and never so little that it lets one go for next to nothing.</summary>
    private static double MostFor(IDesk desk, PatentsRecord rules, LotKind kind, DefinitionId? patent)
    {
        CardRecord? card = kind == LotKind.Patent && patent is DefinitionId id ? rules.Find(id) : null;
        if (card != null && !LotWorth.IsOfUse(desk, card))
        {
            return 0d;
        }

        double worth = kind == LotKind.Claim ? LotWorth.OfClaim(desk) : kind == LotKind.ComingDeposit && patent is DefinitionId fill ? LotWorth.OfComing(desk, fill) : card != null ? LotWorth.OfPatent(desk, card) : 0d;
        double toEachRival = rules.LosersPerMille / 1000d / SimMath.Max(1, Ploys.RivalsOf(desk).Count);
        return SimMath.Max(rules.BidStep, worth) * desk.Character.BidPerMille / 1000d / (1d + toEachRival);
    }

    /// <summary>Offers a Patent it owns to the poorest rival, takes a licence that brings more than it costs, and ends one that doesn't any more. To its only rival it offers none.</summary>
    private void TradeLicence(IDesk desk, PatentsRecord rules, PatentView patent)
    {
        if (rules.Find(patent.Patent) is not CardRecord card)
        {
            return;
        }

        double each = LotWorth.PerMinute(desk, card) * rules.LicenceSeconds / 60d;
        if (patent.Owner == desk.Seat)
        {
            List<SideView> rivals = Ploys.RivalsOf(desk);
            if (patent.Licensee != null || patent.Offer != null || rivals.Count < 2 || !IsDue(desk, patent.Patent))
            {
                return;
            }

            SideView poorest = rivals[0];
            foreach (SideView rival in rivals)
            {
                poorest = Ploys.WorthOf(rival) < Ploys.WorthOf(poorest) ? rival : poorest;
            }

            desk.Does(MatchOrder.OfferLicence(desk.Seat, patent.Patent, poorest.Side, Credits.Of(SimMath.Min(desk.Rules.LicenceCredits, rules.MostLicenceCredits))));
            _licences.Forget(patent.Patent);
        }
        else if (patent.Offer is LicenceOffer offer && offer.To == desk.Seat && BusinessWorld.ToDouble(offer.Each) < SimMath.Min(each, desk.BasePurse) && IsDue(desk, patent.Patent))
        {
            desk.Does(MatchOrder.TakeLicence(desk.Seat, patent.Patent, offer.Each));
            _licences.Forget(patent.Patent);
        }
        else if (patent.Licensee == desk.Seat && !patent.IsLicenceEnding && BusinessWorld.ToDouble(patent.LicencePrice) > each && IsDue(desk, patent.Patent))
        {
            desk.Does(MatchOrder.EndLicence(desk.Seat, patent.Patent));
            _licences.Forget(patent.Patent);
        }
    }

    private bool IsDue(IDesk desk, DefinitionId patent) => _licences.IsDue(patent, desk.Seconds, desk.Rules.DoubtLeastSeconds, desk.Rules.DoubtMostSeconds);
}
