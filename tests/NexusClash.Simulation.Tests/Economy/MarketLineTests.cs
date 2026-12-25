using System;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>The two automatic lines of a Good: "keep so many, sell the rest above a price" and "buy up to so many below a price".</summary>
public sealed class MarketLineTests
{
    private static readonly int _act = TickRate.TicksPerSecond / TestEconomy.Economy.LineTradesPerSecond;

    [Fact]
    public void ASellLineSellsWhatIsOverTheAmountToKeepWhileThePriceIsAboveIts()
    {
        Match match = TestEconomy.OnFlatGround();
        Set(match, MatchOrder.SetSellLine(SideId.Cyan, ShippedGoods.Wood, keep: 5, above: Credits.Of(1)));
        Set(match, MatchOrder.SetSellLine(SideId.Cyan, ShippedGoods.Ore, keep: 0, above: match.Market!.PriceOf(ShippedGoods.Ore)));

        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);

        Assert.Equal(5, Stock(match, ShippedGoods.Wood));
        Assert.Equal(20, Stock(match, ShippedGoods.Ore));
        Assert.True(match.BooksOf(SideId.Cyan)!.Credits > Credits.Of(500));

        // A line stops by itself when its own sales bring the price down to what the player asked for.
        Set(match, MatchOrder.SetSellLine(SideId.Cyan, ShippedGoods.Ore, keep: 0, above: Credits.Of(11)));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.InRange(Stock(match, ShippedGoods.Ore), 1, 19);
        Assert.True(match.Market.PriceOf(ShippedGoods.Ore) <= Credits.Of(11));
    }

    [Fact]
    public void ABuyLineBuysUpToItsAmountWhileThePriceIsBelowItsAndTheSideCanPay()
    {
        Match match = TestEconomy.OnFlatGround();
        Set(match, MatchOrder.SetBuyLine(SideId.Cyan, ShippedGoods.Wood, upTo: 25, below: Credits.Of(1000)));
        Set(match, MatchOrder.SetBuyLine(SideId.Cyan, ShippedGoods.Ore, upTo: 60, below: match.Market!.PriceOf(ShippedGoods.Ore)));

        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);

        Assert.Equal(25, Stock(match, ShippedGoods.Wood));
        Assert.Equal(20, Stock(match, ShippedGoods.Ore));

        Set(match, MatchOrder.SetBuyLine(SideId.Cyan, ShippedGoods.Crystal, upTo: 1000, below: Credits.Of(1000)));
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.InRange(Stock(match, ShippedGoods.Crystal), 5, 19);
        Assert.True(match.BooksOf(SideId.Cyan)!.Credits >= default(Credits), "A line never makes a Debt.");
    }

    [Fact]
    public void ALineActsAtMostASetNumberOfTimesASecondHoweverOftenItIsSet()
    {
        Match match = TestEconomy.OnFlatGround();
        MatchOrder line = MatchOrder.SetSellLine(SideId.Cyan, ShippedGoods.Wood, keep: 0, above: default);
        int most = TestEconomy.Economy.LineTradesPerSecond * TestEconomy.Economy.LineTradeAmount;
        int acts = 0;
        int before = Stock(match, ShippedGoods.Wood);
        for (int i = 0; i < TickRate.TicksPerSecond; i++)
        {
            Set(match, line);
            int now = Stock(match, ShippedGoods.Wood);
            acts += now < before ? 1 : 0;
            before = now;
        }

        Assert.Equal(TestEconomy.Economy.LineTradesPerSecond, acts);
        Assert.Equal(20 - most, before);
    }

    /// <summary>Left alone, a Side with both lines on a Good only ever goes one way: what one line did the other never undoes.</summary>
    [Fact]
    public void ALineNeverWorksAgainstTheSidesOwnOtherLine()
    {
        Random random = new(148);
        for (int run = 0; run < 60; run++)
        {
            Match match = TestEconomy.OnFlatGround();
            int stock = random.Next(0, TestEconomy.Room);
            TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: stock));
            Set(match, MatchOrder.SetSellLine(SideId.Cyan, ShippedGoods.Wood, random.Next(0, 40), new Credits(random.Next(700, 1300))));
            Set(match, MatchOrder.SetBuyLine(SideId.Cyan, ShippedGoods.Wood, random.Next(1, 60), new Credits(random.Next(700, 1300))));
            bool bought = false;
            bool sold = false;
            for (int i = 0; i < 8 * TickRate.TicksPerSecond / _act; i++)
            {
                TestMatches.RunTicks(match, _act);
                int now = Stock(match, ShippedGoods.Wood);
                bought |= now > stock;
                sold |= now < stock;
                stock = now;
            }

            Assert.False(bought && sold, $"Run {run} traded both ways.");
        }
    }

    [Fact]
    public void AClearedLineRestsAndABadOneIsRefused()
    {
        Match match = TestEconomy.OnFlatGround();
        Set(match, MatchOrder.SetSellLine(SideId.Cyan, ShippedGoods.Wood, keep: 15, above: default));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Set(match, MatchOrder.ClearSellLine(SideId.Cyan, ShippedGoods.Wood));
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Wood, 10);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);

        Assert.Equal(25, Stock(match, ShippedGoods.Wood));
        Assert.Equal(OrderRejection.InvalidOrder, Order(match, MatchOrder.SetSellLine(SideId.Cyan, ShippedGoods.Wood, int.MinValue, default)));
        Assert.Equal(OrderRejection.InvalidOrder, Order(match, MatchOrder.SetBuyLine(SideId.Cyan, ShippedGoods.Wood, 5, new Credits(-1))));
        Assert.Equal(OrderRejection.NotOnMarket, Order(match, MatchOrder.SetBuyLine(SideId.Cyan, ShippedGoods.Metal, 5, Credits.Of(5))));
        Assert.Equal(OrderRejection.NotOwned, Order(match, MatchOrder.SetBuyLine(SideId.Orange, ShippedGoods.Wood, 5, Credits.Of(5))));
    }

    private static int Stock(Match match, DefinitionId good) => match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, good);

    private static void Set(Match match, MatchOrder order) => Assert.Equal(OrderRejection.None, Order(match, order));

    private static OrderRejection Order(Match match, MatchOrder order) => TestMatches.Order(match, SideId.Cyan, order).Rejection;
}
