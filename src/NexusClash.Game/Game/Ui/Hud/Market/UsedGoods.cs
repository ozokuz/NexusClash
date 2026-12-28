using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.Market;

/// <summary>
/// The Goods that somebody has or trades in a match, as far as the viewer may know: one that a Side has whose Goods the viewer sees, one with a line of the viewer's own, so that they find it again, one whose Shelf or price
/// ever moved, which everybody sees, and one that the board, a Trader or the ticker names. That a rival has some without trading them is not told, and a line of somebody else is no trade yet. A Good stays one of them for the rest of the match.
/// </summary>
public sealed class UsedGoods
{
    private readonly HashSet<DefinitionId> _used = [];

    public bool Contains(DefinitionId good) => _used.Contains(good);

    public void Clear() => _used.Clear();

    /// <summary>Learns from what the viewer sees now.</summary>
    /// <param name="normalShelf">How many of a Good the Exchange has when nobody traded any.</param>
    public void Learn(MatchView view, System.Func<DefinitionId, int> normalShelf)
    {
        if (view.Market is not MarketView market)
        {
            return;
        }

        _used.UnionWith(market.Goods.Where(good => good.Shelf != normalShelf(good.Good) || good.Lent != 0 || good.History.Any(price => price != good.Price)).Select(good => good.Good));
        _used.UnionWith(view.Sides.SelectMany(side => side.Goods ?? default).Where(held => held.Amount > 0).Select(held => held.Good));
        _used.UnionWith(view.Sides.Where(side => view.Controlled.Contains(side.Side)).SelectMany(side => side.MarketLines ?? []).Select(lines => lines.Good));

        _used.UnionWith(market.Contracts.Select(contract => contract.Good));
        _used.UnionWith(market.Ticker.OfType<GoodTraded>().Select(trade => trade.Good));
        if (market.Trader is TraderVisit trader)
        {
            _used.Add(trader.Good);
        }
    }
}
