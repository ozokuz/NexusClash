using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.Ui.Hud.Auctions;

/// <summary>What the HUD says about auctions, Patents and licences. The reader is null for a Spectator.</summary>
public static class AuctionText
{
    /// <summary>"Cold Crucible", "a Claim", or "the Hull that falls".</summary>
    public static string Lot(LotKind kind, DefinitionId? patent) => kind == LotKind.ComingDeposit && patent is DefinitionId fill ? $"the {MatchConfig.GetFillDisplayName(fill)} that falls" : patent is DefinitionId id ? MatchConfig.GetCardDisplayName(id) : kind == LotKind.Claim ? "a Claim" : "a Patent";

    /// <summary>"Cold Crucible: you lead with 240".</summary>
    public static string Current(AuctionView auction, SideId? reader)
    {
        string state = auction.Leader is not SideId leader ? "no bid yet" : $"{(leader == reader ? "you lead" : $"{SideNames.Of(leader)} leads")} with {CreditsText.Whole(auction.Bid)}";
        return $"{Schemes.SchemesText.Sentence(Lot(auction.Kind, auction.Patent))}: {state}";
    }

    /// <summary>"Next: Deep Drill and a Claim", what is sold one after the other at the next time; what comes after the last one is that nothing does.</summary>
    public static string Next(IReadOnlyList<UpcomingLotView> upcoming) =>
        upcoming.Count == 0 ? "No more auctions" : $"Next: {string.Join(" and ", AtNextTime(upcoming).Select(lot => Lot(lot.Kind, lot.Patent)))}";

    /// <summary>The lots that come at the time of the first one.</summary>
    public static IEnumerable<UpcomingLotView> AtNextTime(IReadOnlyList<UpcomingLotView> upcoming) => upcoming.TakeWhile(lot => lot.SecondsToOpen <= upcoming[0].SecondsToOpen);

    /// <summary>"in 3:12".</summary>
    public static string In(float seconds) => $"in {TickerText.Span(Mathf.CeilToInt(seconds))}";

    /// <summary>"Cyan has Cold Crucible now, for 240 Credits. You get 60." Nobody but the losers gets a share.</summary>
    public static string Closed(AuctionClosed sold, SideId? reader, bool sharesIt)
    {
        string who = sold.Side == reader ? "You have" : $"{SideNames.Of(sold.Side)} has";
        string share = sharesIt && sold.Share > default(Credits) ? $" You get {CreditsText.Whole(sold.Share)}." : string.Empty;
        return $"{who} {Lot(sold.Lot, sold.Patent)} now, for {CreditsText.Whole(sold.Paid)} Credits.{share}";
    }

    /// <summary>", for Glass" after what <see cref="Licence"/> says, when whoever the Patent works for named a Good for it; empty otherwise. A licensee reads of its own.</summary>
    public static string Named(PatentView patent, MatchView view, SideId? reader, MatchGoods goods)
    {
        SideId whose = patent.Licensee is SideId licensee && licensee == reader ? licensee : patent.Owner;
        return view.Cards.FirstOrDefault(card => card.Card == patent.Patent && card.Target.Side == whose)?.Named is DefinitionId named ? $", for {goods.GetDisplayName(named)}" : string.Empty;
    }

    /// <summary>What there is to say of <paramref name="patent"/> beside its name: whose it is, and what its licence costs whom.</summary>
    public static string Licence(PatentView patent, SideId? reader, int everySeconds)
    {
        string owner = patent.Owner == reader ? "yours" : $"{SideNames.Of(patent.Owner)}'s";
        string each = $"every {everySeconds} s";
        return patent.IsLicenceEnding && patent.Licensee is SideId last
                ? $"{owner}, {(last == reader ? "you use" : $"{SideNames.Of(last)} uses")} it until the time paid for is over"
            : patent.Licensee is SideId licensee
                ? $"{owner}, {(licensee == reader ? "you pay" : $"{SideNames.Of(licensee)} pays")} {CreditsText.Whole(patent.LicencePrice)} {each}"
            : patent.Offer is LicenceOffer offer && patent.Owner != reader
                ? $"{owner}, {(offer.To == reader ? "yours to use" : $"{SideNames.Of(offer.To)}'s to use")} for {CreditsText.Whole(offer.Each)} {each}"
            : owner;
    }
}
