using System;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The automatic lines of each Side: standing Orders to sell or buy a Good by its price. They trade like the player does, at the
/// same prices and never into Debt, a few pieces at a time and only so many times a second (<see cref="EconomyRecord.LineTradesPerSecond"/>).
/// </summary>
public sealed partial class Match
{
    /// <summary>Every Side's lines, in Seat order; empty without an economy.</summary>
    private MarketLines[] _marketLines = [];

    /// <summary>The automatic lines of <paramref name="side"/>; null when the mode has no economy.</summary>
    public MarketLines? MarketLinesOf(SideId side) => Array.Find(_marketLines, lines => lines.Side == side);

    private void OpenMarketLines(Market market) => _marketLines = [.. _sides.Select(side => new MarketLines(side, market))];

    private OrderOutcome SubmitLine(SideId issuer, MatchOrder order, OrderTag tag)
    {
        if (order.Value < 0 || order.Price < default(Credits))
        {
            return OrderOutcome.Refuse(tag, order.Kind, OrderRejection.InvalidOrder);
        }

        if (order.Definition is not DefinitionId good || _market?.Trades(good) != true)
        {
            return OrderOutcome.Refuse(tag, order.Kind, OrderRejection.NotOnMarket);
        }

        MarketLines lines = MarketLinesOf(issuer)!;
        switch (order.Kind)
        {
            case MatchOrderKind.SetSellLine:
                lines.SetSell(good, new SellLine(order.Value, order.Price));
                break;
            case MatchOrderKind.SetBuyLine:
                lines.SetBuy(good, new BuyLine(order.Value, order.Price));
                break;
            case MatchOrderKind.ClearSellLine:
                lines.SetSell(good, null);
                break;
            default:
                lines.SetBuy(good, null);
                break;
        }

        return new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1);
    }

    /// <summary>
    /// Lets every line trade once when this tick is one of the set number a second. Goods go in the Market's order and Sides in Seat
    /// order, starting one Seat later each time, so that no Seat always gets the best price.
    /// </summary>
    private void TickMarketLines(Market market)
    {
        EconomyRecord economy = Mode.Economy!;
        long turn = _tick * economy.LineTradesPerSecond / TickRate.TicksPerSecond;
        if (turn == (_tick + 1) * economy.LineTradesPerSecond / TickRate.TicksPerSecond)
        {
            return;
        }

        foreach (GoodRecord good in market.Goods)
        {
            for (int i = 0; i < _marketLines.Length; i++)
            {
                MarketLines lines = _marketLines[(int)((turn + i) % _marketLines.Length)];
                if (!IsOutOfPlay(lines.Side))
                {
                    TradeByLines(lines.Side, lines.Of(good.Id), market, good, economy);
                }
            }
        }
    }

    private void TradeByLines(SideId side, GoodLines lines, Market market, GoodRecord good, EconomyRecord economy)
    {
        int stock = Goods.Available(side, GoodsContext.SideWide, good.Id);
        int sold = lines.PiecesToSell(good, market.PricedShelfOf(good.Id), stock, economy.LineTradeAmount);
        if (sold > 0)
        {
            Sell(side, market, good.Id, sold);
            return;
        }

        if (lines.Buy == null)
        {
            return;
        }

        int bought = lines.PiecesToBuy(good, market.PricedShelfOf(good.Id), market.ShelfOf(good.Id), stock, RoomOf(side), SpendableOf(side), economy.LineTradeAmount);
        while (bought > 0 && PriceToBuy(side, market, good.Id, bought) > SpendableOf(side))
        {
            // It pays more than the Market asks: then it buys fewer.
            bought--;
        }

        if (bought > 0)
        {
            Buy(side, market, good.Id, bought);
        }
    }

    private void WalkMarketLines(IStateWalker walker)
    {
        foreach (MarketLines lines in _marketLines)
        {
            lines.Walk(walker);
        }
    }
}
