using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>The Broker's Office: whose names and lines it shows, and what a loan costs.</summary>
public sealed class BrokerTests
{
    private static readonly Vector3 _spot = new(-6f, 0f, -6f);

    /// <summary>Without an office a Guest is sent the same to the byte whoever traded and borrowed, so nothing in it tells who.</summary>
    [Fact]
    public void OnlyASideWithAFinishedOfficeIsSentTheHiddenNames()
    {
        byte[] SentAfterDealsBy(SideId trader)
        {
            Match match = TestDeals.OnFlatGround(format: MatchFormat.FreeForAllFour, definitions: TestDeals.WithOffices());

            // Both have an office, so that only the deals differ.
            match.AddBuilding(SideId.Cyan, TestDeals.Office, _spot);
            match.AddBuilding(SideId.Orange, TestDeals.Office, -_spot);
            match.AddBuilding(SideId.Lime, TestDeals.Office, new Vector3(6f, 0f, -6f), underConstruction: true);
            TestMatches.Order(match, trader, MatchOrder.BuyGood(trader, ShippedGoods.Wood, 12));
            TestMatches.Order(match, trader, MatchOrder.BorrowGood(trader, ShippedGoods.Ore));

            SideId other = trader == SideId.Cyan ? SideId.Orange : SideId.Cyan;
            Assert.All(TestDeals.Seen(match, other).Market!.Ticker, entry => Assert.Equal(trader, entry.Side));
            Assert.Null(TestDeals.Seen(match, other).SideOf(trader)!.Broker);

            // Everyone sees the Worth, and that may tell; the rest may not.
            MatchView view = Observer.Observe(match, Viewer.Of(SideId.Lime));
            return MatchSnapshot.Encode(view with { Sides = [.. view.Sides.Select(side => side with { Worth = null })] }, []);
        }

        byte[] sent = SentAfterDealsBy(SideId.Cyan);
        Assert.Equal(sent, SentAfterDealsBy(SideId.Orange));
        Assert.Equal([null, null], MatchSnapshot.Decode(sent).View.Market!.Ticker.Select(entry => entry.Side));
    }

    [Fact]
    public void AnOfficeReadsTheLinesOfOneRivalAtATimeForAsLongAsItStands()
    {
        Match match = TestDeals.OnFlatGround(format: MatchFormat.FreeForAllFour, definitions: TestDeals.WithOffices());
        foreach (SideId rival in (SideId[])[SideId.Orange, SideId.Lime])
        {
            TestMatches.Order(match, rival, MatchOrder.SetSellLine(rival, ShippedGoods.Ore, 7, Credits.Of(900)));
        }

        Assert.Equal(OrderRejection.NeedsBrokersOffice, Give(match, MatchOrder.WatchRival(SideId.Cyan, SideId.Orange)));
        EntityId office = match.AddBuilding(SideId.Cyan, TestDeals.Office, _spot);
        Assert.Equal(OrderRejection.InvalidTarget, Give(match, MatchOrder.WatchRival(SideId.Cyan, SideId.Cyan)));

        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.WatchRival(SideId.Cyan, SideId.Orange)));
        Assert.Equal((true, false), Reads(match));

        // Another one takes a while, and until then it still reads the first.
        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.WatchRival(SideId.Cyan, SideId.Lime)));
        TestLand.RunSeconds(match, TestDeals.Brokerage.WatchChangeSeconds - 1);
        Assert.Equal((true, false), Reads(match));
        TestLand.RunSeconds(match, 2);
        Assert.Equal((false, true), Reads(match));

        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.ForUnits(MatchOrderKind.DebugDestroy, SideId.Cyan, [], office)));
        TestMatches.RunTicks(match, 1);
        Assert.Equal((false, false), Reads(match));
    }

    /// <summary>Borrow, sell, buy back and return with nobody else about: only the Exchange's fee is lost.</summary>
    [Fact]
    public void ALoanEarnsNothingWhileThePriceStaysAsItIs()
    {
        Match match = Borrowed(out Loan loan);
        Credits before = TestLand.CreditsOf(match, SideId.Cyan) + loan.Deposit;
        Credits worth = match.WorthOf(SideId.Cyan)!.Value.Worth;
        Assert.Equal(OrderRejection.HasLoan, Give(match, MatchOrder.BorrowGood(SideId.Cyan, ShippedGoods.Wood)));

        TestMatches.Order(match, SideId.Cyan, MatchOrder.SellGood(SideId.Cyan, loan.Good, loan.Amount));
        Assert.Equal(OrderRejection.NotEnoughGoods, Give(match, MatchOrder.ReturnLoan(SideId.Cyan)));
        TestLand.RunSeconds(match, 1);
        Assert.True(match.WorthOf(SideId.Cyan)!.Value.Worth <= worth, "Selling what it borrowed made the Side richer.");
        TestMatches.Order(match, SideId.Cyan, MatchOrder.BuyGood(SideId.Cyan, loan.Good, loan.Amount));
        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.ReturnLoan(SideId.Cyan)));

        Assert.InRange(TestLand.CreditsOf(match, SideId.Cyan).Hundredths, before.Hundredths * 9 / 10, before.Hundredths);
        Assert.Null(match.DeskOf(SideId.Cyan)!.Loan);
        Assert.Equal(OrderRejection.NoLoan, Give(match, MatchOrder.ReturnLoan(SideId.Cyan)));
    }

    /// <summary>The match brings back what the Side has and buys the rest at the price of that day, even into Debt; losing the office changes nothing.</summary>
    [Fact]
    public void ALoanThatCantBeReturnedIsBoughtBackAtTodaysPrice()
    {
        Match match = Borrowed(out Loan loan);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SellGood(SideId.Cyan, loan.Good, loan.Amount - 5));
        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.ForUnits(MatchOrderKind.DebugDestroy, SideId.Cyan, [], match.Buildings.Single(building => building.Definition == TestDeals.Office).Id)));
        TestDebt.Give(match, SideId.Cyan, 0, [new GoodAmount(loan.Good, 5)]);

        // Somebody else empties the Shelf, which makes it dear.
        match.Market!.Take(loan.Good, match.Market.ShelfOf(loan.Good));
        TestMatches.RunTicks(match, (int)(loan.DueAt - match.Tick));
        Assert.Equal(loan, match.DeskOf(SideId.Cyan)!.Loan);
        TestMatches.RunTicks(match, 1);

        Assert.Null(match.DeskOf(SideId.Cyan)!.Loan);
        Assert.Equal(0, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, loan.Good));
        Assert.Equal(loan.Amount, match.Market.ShelfOf(loan.Good));
        Assert.True(match.BooksOf(SideId.Cyan)!.Debt > default(Credits), "Buying at three times the price cost no more than the deposit.");
    }

    /// <summary>A match in which Cyan has an office and has just borrowed Ore.</summary>
    private static Match Borrowed(out Loan loan)
    {
        Match match = TestDeals.OnFlatGround(definitions: TestDeals.WithOffices());
        TestMatches.SetGoods(match, SideId.Cyan, []);
        Assert.Equal(OrderRejection.NeedsBrokersOffice, Give(match, MatchOrder.BorrowGood(SideId.Cyan, ShippedGoods.Ore)));
        match.AddBuilding(SideId.Cyan, TestDeals.Office, _spot);
        TestLand.RunSeconds(match, 1);
        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.BorrowGood(SideId.Cyan, ShippedGoods.Ore)));
        loan = match.DeskOf(SideId.Cyan)!.Loan!;
        Assert.Equal(loan, TestDeals.Seen(match, SideId.Cyan).SideOf(SideId.Cyan)!.Broker!.Loan);
        return match;
    }

    private static (bool Orange, bool Lime) Reads(Match match)
    {
        MatchView view = TestDeals.Seen(match, SideId.Cyan);
        return (view.SideOf(SideId.Orange)!.MarketLines != null, view.SideOf(SideId.Lime)!.MarketLines != null);
    }

    private static OrderRejection Give(Match match, MatchOrder order) => TestMatches.Order(match, order.Side, order).Rejection;
}
