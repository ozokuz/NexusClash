using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>The economy as a viewer knows it: everyone the Market, only the Side itself and Spectators its books.</summary>
public static partial class Observer
{
    private static MarketView? MarketOf(Match match) => match.Market is not Market market
        ? null
        : new MarketView(
            [.. market.Goods.Select(good => new MarketGoodView(good.Id, market.PriceOf(good.Id), market.ShelfOf(good.Id)))],
            match.SecondsToSettlement,
            match.Exchange);

    private static SideBooksView? BooksViewOf(Match match, SideId side) =>
        match.BooksOf(side) is SideBooks books ? new SideBooksView(books.Credits, match.UpkeepOf(side)) : null;
}
