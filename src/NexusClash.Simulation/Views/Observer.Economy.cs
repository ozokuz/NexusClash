using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>The economy as a viewer knows it: everyone the Market, only the Side itself and Spectators its books, its lines and its name on the ticker.</summary>
public static partial class Observer
{
    private static MarketView? MarketOf(Match match, SideId? viewer)
    {
        if (match.Market is not Market market)
        {
            return null;
        }

        TraderVisit? trader = match.TraderKnownToSeat(viewer);
        return new MarketView(
            [.. market.Goods.Select(good => new MarketGoodView(good.Id, market.PriceOf(good.Id), market.ShelfOf(good.Id)) { Lent = market.PricedShelfOf(good.Id) - market.ShelfOf(good.Id), History = match.PriceHistory!.Of(good.Id) })],
            match.SecondsToSettlement,
            match.Exchange)
        {
            Ticker = [.. match.Ticker!.Entries.Select(entry => AsKnown(match, entry, viewer))],
            Contracts = [.. match.Contracts],
            Landings = [.. match.Landings],
            ComingContracts = match.ContractsComingFor(viewer),
            Trader = trader,
            SentToTrader = trader is { Id: EntityId place }
                ? [.. MatchFormats.Sides(match.Settings.Format).Select(side => new RaceCount(side, match.SentTo(place, side))).Where(race => race.Sent > 0)]
                : [],
        };
    }

    /// <summary>
    /// <paramref name="entry"/> as <paramref name="viewer"/>, null for a Spectator, gets it: without the names it may not know, and with what false news says in place of the truth. A Spectator reads that it is false,
    /// and who had it spread for as long as the match remembers.
    /// </summary>
    private static TickerEntry AsKnown(Match match, TickerEntry entry, SideId? viewer)
    {
        switch (entry)
        {
            case FalseNews news:
                return viewer != null ? news.Shown : news with { Side = SenderOfNews(match, news) };
            case ShareTraded { IsFromDisguised: true, From: SideId from } share when viewer is SideId side && !match.Control.MayOrder(side, from):
                entry = share with { From = null };
                break;
        }

        return MayName(match, entry, viewer) ? entry : entry with { Side = null };
    }

    /// <summary>The ticker as the player in <paramref name="seat"/> reads it, as a view has it.</summary>
    internal static IEnumerable<TickerEntry> NewsFor(Match match, SideId seat)
    {
        SideId? trader = TraderOf(match, seat);
        return match.Ticker?.Entries.Select(entry => AsKnown(match, entry, trader)) ?? [];
    }

    private static SideId? SenderOfNews(Match match, FalseNews news)
    {
        foreach (SchemeHit hit in match.SchemeHits)
        {
            if (news.Shown.Subject is CardTarget subject && match.IsBehind(hit, news.Tick, subject))
            {
                return hit.Sender;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether <paramref name="viewer"/>, null for a Spectator, may know who a ticker entry is about. This is the only place that says so: whatever
    /// else hides or shows a name belongs here. It goes by the Sides the Seat gives Orders for now, not by the one it started with, which a rival may have bought; and a name that is hidden never leaves the Host.
    /// </summary>
    private static bool MayName(Match match, TickerEntry entry, SideId? viewer) =>
        viewer is not SideId side || (entry.Side is SideId named && match.Control.MayOrder(side, named)) || (!entry.IsDisguised && (entry.IsNamePublic || match.KnowsNames(side)));

    private static BrokerView? BrokerViewOf(Match match, SideId side) =>
        match.DeskOf(side) is BrokerDesk desk && !match.IsBranch(side) ? new BrokerView(match.HasBrokersOffice(side), desk.Watched, desk.Next, desk.ChangesAt, desk.Loan) : null;

    private static SideBooksView? BooksViewOf(Match match, SideId side) =>
        match.BooksOf(side) is SideBooks books ? new SideBooksView(books.Credits, match.UpkeepOf(side), match.DebtLimitToShow(side)) { Bid = match.BidOf(side), Bought = match.BoughtSalesOf(side) } : null;
}
