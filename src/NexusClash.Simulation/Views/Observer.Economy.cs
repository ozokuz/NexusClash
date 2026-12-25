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
            [.. market.Goods.Select(good => new MarketGoodView(good.Id, market.PriceOf(good.Id), market.ShelfOf(good.Id)) { History = match.PriceHistory!.Of(good.Id) })],
            match.SecondsToSettlement,
            match.Exchange)
        {
            Ticker = [.. match.Ticker!.Entries.Select(entry => MayName(entry, viewer) ? entry : entry with { Side = null })],
            Contracts = [.. match.Contracts],
            Landings = [.. match.Landings],
            Trader = match.Trader,
        };

    /// <summary>Whether <paramref name="viewer"/>, null for a Spectator, may know who a ticker entry is about.</summary>
    private static bool MayName(TickerEntry entry, SideId? viewer) => entry.IsNamePublic || viewer == null || entry.Side == viewer;

    private static SideBooksView? BooksViewOf(Match match, SideId side) =>
        match.BooksOf(side) is SideBooks books ? new SideBooksView(books.Credits, match.UpkeepOf(side), match.DebtLimitOf(side)) : null;
}
