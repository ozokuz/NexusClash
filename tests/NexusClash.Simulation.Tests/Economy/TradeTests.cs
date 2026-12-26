using System;
using System.Numerics;
using System.Diagnostics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>What a Side can and can't do at the Exchange.</summary>
public sealed class TradeTests
{
    private static readonly DefinitionId[] _traded = [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal];

    /// <summary>Whatever a Side buys and sells, by hand or by its lines, borrows, brings back and waits for, once its Stockpile is as it was it has no more Credits than before.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void NoSequenceOfTradesByOneSideEarnsCredits(int seed)
    {
        Random random = new(seed);
        Match match = WithAnOffice();
        GoodAmounts opening = TestMatches.GoodsOf(match, SideId.Cyan);
        for (int i = 0; i < 200; i++)
        {
            DefinitionId good = _traded[random.Next(_traded.Length)];
            int amount = random.Next(1, 25);
            if (random.Next(2) == 0)
            {
                TestEconomy.Buy(match, good, amount);
            }
            else
            {
                TestEconomy.Sell(match, good, amount);
            }

            if (random.Next(3) == 0)
            {
                Credits price = new(random.Next(500, 4000));
                TestMatches.Order(match, SideId.Cyan, random.Next(2) == 0
                    ? MatchOrder.SetSellLine(SideId.Cyan, good, random.Next(0, 40), price)
                    : MatchOrder.SetBuyLine(SideId.Cyan, good, random.Next(1, 60), price));
            }

            if (random.Next(3) == 0)
            {
                TestMatches.Order(match, SideId.Cyan, random.Next(2) == 0 ? MatchOrder.BorrowGood(SideId.Cyan, good) : MatchOrder.ReturnLoan(SideId.Cyan));
            }

            // Long enough at times for the Shelves to drift.
            TestMatches.RunTicks(match, random.Next(4) == 0 ? random.Next(300) : 0);
            if (i % 20 == 19)
            {
                AssertNothingEarned(match, opening);
            }
        }
    }

    /// <summary>What is lent can't be bought, but the price goes on as if it were there: otherwise a Side could sell its own while its loan makes them dear, and buy them back once it doesn't.</summary>
    [Fact]
    public void ALoanTakesGoodsOffTheShelfButNeverMovesThePrice()
    {
        Match match = WithAnOffice();
        Market market = match.Market!;
        Credits price = market.PriceOf(ShippedGoods.Ore);

        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.BorrowGood(SideId.Cyan, ShippedGoods.Ore)).Rejection);
        Assert.Equal((price, 20), (market.PriceOf(ShippedGoods.Ore), market.ShelfOf(ShippedGoods.Ore)));
        MarketGoodView seen = Assert.Single(TestDeals.Seen(match, SideId.Orange).Market!.Goods, good => good.Good == ShippedGoods.Ore);
        Assert.Equal((price, 20, 20), (seen.Price, seen.Shelf, seen.Lent));
        Assert.Equal(OrderRejection.ShelfTooEmpty, TestEconomy.Buy(match, ShippedGoods.Ore, 21, SideId.Orange));

        // Sells its own 20, brings the loan back and buys them again.
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Ore, 20));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.ReturnLoan(SideId.Cyan)).Rejection);
        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, ShippedGoods.Ore, 20));

        Assert.Equal((price, 40), (market.PriceOf(ShippedGoods.Ore), market.ShelfOf(ShippedGoods.Ore)));
        Assert.True(match.BooksOf(SideId.Cyan)!.Credits <= Credits.Of(500));
    }

    [Fact]
    public void ATradeThatCantBeDoneInFullIsRefusedAsAWhole()
    {
        Match match = TestEconomy.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: TestEconomy.Room - 5));
        GoodAmounts goods = TestMatches.GoodsOf(match, SideId.Cyan);

        Assert.Equal(OrderRejection.ShelfTooEmpty, TestEconomy.Buy(match, ShippedGoods.Crystal, 21));
        Assert.Equal(OrderRejection.NotEnoughCredits, TestEconomy.Buy(match, ShippedGoods.Crystal, 20));
        Assert.Equal(OrderRejection.StockpileFull, TestEconomy.Buy(match, ShippedGoods.Wood, 6));
        Assert.Equal(OrderRejection.NotEnoughGoods, TestEconomy.Sell(match, ShippedGoods.Wood, 56));

        // A price is counted piece by piece, so a Guest that names this many must not have the Host count them, which takes half a minute.
        var time = Stopwatch.StartNew();
        Assert.Equal(OrderRejection.NotEnoughGoods, TestEconomy.Sell(match, ShippedGoods.Wood, MatchOrder.QueuedFlag - 1));
        Assert.InRange(time.Elapsed.TotalSeconds, 0d, 5d);

        Assert.Equal(OrderRejection.NotOnMarket, TestEconomy.Buy(match, ShippedGoods.Metal, 1));
        Assert.Equal(OrderRejection.InvalidOrder, TestEconomy.Buy(match, ShippedGoods.Wood, 0));
        Assert.NotEqual(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Wood, -5));

        Assert.Equal(goods, TestMatches.GoodsOf(match, SideId.Cyan));
        Assert.Equal(Credits.Of(500), match.BooksOf(SideId.Cyan)!.Credits);
        Assert.Equal(20, match.Market!.ShelfOf(ShippedGoods.Crystal));
    }

    [Fact]
    public void NothingIsTradedInAModeWithoutAMarket()
    {
        Match match = TestMatches.OnFlatGround(definitions: TestEconomy.Definitions());

        Assert.Equal(OrderRejection.NotOnMarket, TestEconomy.Buy(match, ShippedGoods.Wood, 1));
        Assert.Null(match.BooksOf(SideId.Cyan));
    }

    [Fact]
    public void ATradeMovesGoodsCreditsAndTheShelfTogetherAndTheShelfDriftsBack()
    {
        Match match = TestEconomy.OnFlatGround();
        Credits cost = match.Market!.CostOf(ShippedGoods.Ore, 20);

        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, ShippedGoods.Ore, 20));

        Assert.Equal(40, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Ore));
        Assert.Equal(Credits.Of(500) - cost, match.BooksOf(SideId.Cyan)!.Credits);
        Assert.Equal(20, match.Market.ShelfOf(ShippedGoods.Ore));

        // A tenth of a gap of 20 each settlement: about 2 pieces in the first one, all but the last few in the end.
        TestEconomy.RunToSettlement(match);
        Assert.InRange(match.Market.ShelfOf(ShippedGoods.Ore), 21, 22);
        TestMatches.RunTicks(match, 60 * TestEconomy.SettlementSeconds * TickRate.TicksPerSecond);
        Assert.Equal(40, match.Market.ShelfOf(ShippedGoods.Ore));
    }

    [Fact]
    public void WhatTheStockpileHasNoRoomForIsSoldInTheSameTick()
    {
        Match match = TestEconomy.OnFlatGround();
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Of(wood: 50, metal: 100));
        Credits earned = match.Market!.EarnedBy(ShippedGoods.Wood, 10);

        TestMatches.RunTicks(match, 1);

        Assert.Equal(TestEconomy.Room, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Wood));
        Assert.Equal(Credits.Of(500) + earned, match.BooksOf(SideId.Cyan)!.Credits);
        Assert.Equal(100, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Metal));
    }

    /// <summary>A match in which Cyan has a Broker's Office, and Shelves drift.</summary>
    private static Match WithAnOffice()
    {
        MatchDefinitions from = TestEconomy.Definitions(TestEconomy.Economy with { Brokerage = TestDeals.Brokerage });
        Match match = TestEconomy.OnFlatGround(from.With(buildings: [.. from.Buildings, from.GetBuilding(TestMatches.Shed) with { Id = TestDeals.Office, IsBrokersOffice = true }]));
        match.AddBuilding(SideId.Cyan, TestDeals.Office, Vector3.Zero);
        return match;
    }

    /// <summary>Brings the Stockpile back to <paramref name="opening"/>, waiting for the Shelves when they are too empty, and compares the Credits.</summary>
    private static void AssertNothingEarned(Match match, GoodAmounts opening)
    {
        TestMatches.Order(match, SideId.Cyan, MatchOrder.ReturnLoan(SideId.Cyan));
        if (match.DeskOf(SideId.Cyan)!.Loan is Loan loan)
        {
            TestMatches.RunTicks(match, (int)(loan.DueAt - match.Tick) + 1);
        }

        foreach (DefinitionId good in _traded)
        {
            TestMatches.Order(match, SideId.Cyan, MatchOrder.ClearSellLine(SideId.Cyan, good));
            TestMatches.Order(match, SideId.Cyan, MatchOrder.ClearBuyLine(SideId.Cyan, good));
        }

        foreach (DefinitionId good in _traded)
        {
            int over = match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, good) - opening[good];
            Assert.True(over <= 0 || TestEconomy.Sell(match, good, over) == OrderRejection.None);
        }

        foreach (DefinitionId good in _traded)
        {
            int missing = opening[good] - match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, good);
            OrderRejection rejection = OrderRejection.None;
            while (missing > 0 && (rejection = TestEconomy.Buy(match, good, missing)) == OrderRejection.ShelfTooEmpty)
            {
                TestMatches.RunTicks(match, TickRate.TicksPerSecond);
            }

            // Too poor to buy its own Goods back: it lost.
            if (rejection == OrderRejection.NotEnoughCredits)
            {
                return;
            }
        }

        Assert.True(match.BooksOf(SideId.Cyan)!.Credits <= Credits.Of(500), $"Trading made {match.BooksOf(SideId.Cyan)!.Credits} of 500 Credits.");
    }
}
