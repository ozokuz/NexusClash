using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>The economy as a viewer knows it: everyone the Market, only the Side itself and Spectators its books, its lines and its name on the ticker.</summary>
public static partial class Observer
{
    private static MarketView? MarketOf(Match match, SideId? viewer) => match.Market is not Market market
        ? null
        : new MarketView(
            [.. market.Goods.Select(good => new MarketGoodView(good.Id, market.PriceOf(good.Id), market.ShelfOf(good.Id)) { Lent = market.PricedShelfOf(good.Id) - market.ShelfOf(good.Id), History = match.PriceHistory!.Of(good.Id) })],
            match.SecondsToSettlement,
            match.Exchange)
        {
            Ticker = [.. match.Ticker!.Entries.Select(entry => MayName(match, entry, viewer) ? entry : entry with { Side = null })],
            Contracts = [.. match.Contracts],
            Landings = [.. match.Landings],
            Trader = match.Trader,
            SentToTrader = match.Trader is { Id: EntityId place }
                ? [.. MatchFormats.Sides(match.Settings.Format).Select(side => new RaceCount(side, match.SentTo(place, side))).Where(race => race.Sent > 0)]
                : [],
        };

    /// <summary>
    /// Whether <paramref name="viewer"/>, null for a Spectator, may know who a ticker entry is about. This is the only place that says so: whatever
    /// else hides or shows a name belongs here. It goes by the Sides the Seat gives Orders for now, not by the one it started with, which a rival may have bought; and a name that is hidden never leaves the Host.
    /// </summary>
    private static bool MayName(Match match, TickerEntry entry, SideId? viewer) =>
        entry.IsNamePublic || viewer is not SideId side || (entry.Side is SideId named && match.Control.MayOrder(side, named)) || match.KnowsNames(side);

    private static BrokerView? BrokerViewOf(Match match, SideId side) =>
        match.DeskOf(side) is BrokerDesk desk && !match.IsBranch(side) ? new BrokerView(match.HasBrokersOffice(side), desk.Watched, desk.Next, desk.ChangesAt, desk.Loan) : null;

    private static SideBooksView? BooksViewOf(Match match, SideId side) =>
        match.BooksOf(side) is SideBooks books ? new SideBooksView(books.Credits, match.UpkeepOf(side), match.DebtLimitToShow(side)) { Bid = match.BidOf(side) } : null;
}
