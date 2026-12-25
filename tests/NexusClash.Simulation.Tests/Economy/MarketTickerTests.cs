using System;
using System.Linq;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>What the Market tells everybody: large trades without a name, and past prices.</summary>
public sealed class MarketTickerTests
{
    /// <summary>What a rival is sent is the same to the byte whoever of two others traded, so nothing in it tells who.</summary>
    [Fact]
    public void ARivalIsSentNothingThatTellsWhoTradedOrHasLines()
    {
        byte[] cyanTraded = SentTo(SideId.Lime, AfterTradeBy(SideId.Cyan));
        byte[] orangeTraded = SentTo(SideId.Lime, AfterTradeBy(SideId.Orange));
        Match withLine = AfterTradeBy(SideId.Cyan, MatchOrder.SetSellLine(SideId.Cyan, ShippedGoods.Ore, 7, Credits.Of(900)));

        Assert.Equal(cyanTraded, orangeTraded);
        Assert.Equal(cyanTraded, SentTo(SideId.Lime, withLine));
        GoodTraded entry = Assert.IsType<GoodTraded>(Assert.Single(MatchSnapshot.Decode(cyanTraded).View.Market!.Ticker));
        Assert.Equal((null, ShippedGoods.Wood, 12, true), (entry.Side, entry.Good, entry.Amount, entry.IsPurchase));
    }

    [Fact]
    public void TheTraderAndSpectatorsAreToldTheNameAndTheLines()
    {
        Match match = AfterTradeBy(SideId.Cyan, MatchOrder.SetSellLine(SideId.Cyan, ShippedGoods.Ore, 7, Credits.Of(900)));
        match.Submit(SideId.Orange, MatchOrder.SetBuyLine(SideId.Orange, ShippedGoods.Wood, 30, new Credits(150)), default);
        TestMatches.RunTicks(match, 1);

        MatchView own = MatchSnapshot.Decode(SentTo(SideId.Cyan, match)).View;
        MatchView spectator = MatchSnapshot.Decode(SentTo(null, match)).View;

        Assert.Equal(SideId.Cyan, own.Market!.Ticker[0].Side);
        Assert.Null(own.SideOf(SideId.Orange)!.MarketLines);
        Assert.Equal(SideId.Cyan, spectator.Market!.Ticker[0].Side);
        Assert.Equal([new GoodLines(ShippedGoods.Ore, new SellLine(7, Credits.Of(900)), null)], spectator.SideOf(SideId.Cyan)!.MarketLines!);
        Assert.Equal([new GoodLines(ShippedGoods.Wood, null, new BuyLine(30, new Credits(150)))], spectator.SideOf(SideId.Orange)!.MarketLines!);
        Assert.All(spectator.Sides, side => Assert.True(side.Goods != null && side.Books != null));
    }

    [Fact]
    public void TheTickerReportsOnlyLargeTradesAndForgetsTheOldest()
    {
        Match match = TestEconomy.OnFlatGround();
        int large = TestEconomy.Economy.LargeTrade;
        TestEconomy.Buy(match, ShippedGoods.Wood, large - 1);
        Assert.Empty(match.Ticker!.Entries);

        for (int i = 0; i < TestEconomy.Economy.TickerLength; i++)
        {
            TestEconomy.Buy(match, ShippedGoods.Ore, large);
            TestEconomy.Sell(match, ShippedGoods.Ore, large);
        }

        Assert.Equal(TestEconomy.Economy.TickerLength, match.Ticker.Entries.Count);
        Assert.Equal(match.Tick - 1, match.Ticker.Entries[^1].Tick);
        Assert.False(((GoodTraded)match.Ticker.Entries[^1]).IsPurchase);
    }

    [Fact]
    public void EveryoneIsSentThePastPricesOldestFirst()
    {
        Match match = TestEconomy.OnFlatGround(TestEconomy.Economy with { PriceSamples = 4 });
        int sample = TestEconomy.Economy.PriceSampleSeconds * TickRate.TicksPerSecond;
        Credits opening = match.Market!.PriceOf(ShippedGoods.Ore);
        TestMatches.RunTicks(match, sample);
        TestEconomy.Buy(match, ShippedGoods.Ore, 20);
        TestMatches.RunTicks(match, sample);
        Credits[] seen = HistoryFor(SideId.Orange, match);

        Assert.Equal([opening, opening], seen[..2]);
        Assert.True(seen[^1] > opening);

        TestMatches.RunTicks(match, 2 * sample);
        Assert.Equal(4, HistoryFor(SideId.Orange, match).Length);
        Assert.Equal(seen[1..], HistoryFor(SideId.Orange, match)[..2]);
    }

    private static Credits[] HistoryFor(SideId side, Match match) =>
        [.. MatchSnapshot.Decode(SentTo(side, match)).View.Market!.Goods.Single(good => good.Good == ShippedGoods.Ore).History];

    /// <summary>A match of three Sides in which <paramref name="side"/> bought 12 Wood and gave <paramref name="order"/>.</summary>
    private static Match AfterTradeBy(SideId side, MatchOrder? order = null)
    {
        Match match = TestEconomy.OnFlatGround(format: MatchFormat.FreeForAllThree);
        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, ShippedGoods.Wood, 12, side));
        if (order != null)
        {
            match.Submit(side, order, default);
        }

        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        return match;
    }

    private static byte[] SentTo(SideId? viewer, Match match) =>
        MatchSnapshot.Encode(Observer.Observe(match, viewer is SideId side ? Viewer.Of(side) : Viewer.Spectator), Array.Empty<TickEvent>());
}
