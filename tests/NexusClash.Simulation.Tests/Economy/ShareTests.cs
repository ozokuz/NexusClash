using System;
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

/// <summary>Buying and selling the ten Shares of a Side, and the dividends they pay.</summary>
public sealed class ShareTests
{
    /// <summary>Orders settle in the order they came in. The second finds the Share gone, or dearer than it agreed to, and pays nothing.</summary>
    [Fact]
    public void OfTwoBuyersOfOneShareInTheSameTickTheFirstGetsIt()
    {
        Match match = TestShares.OnFlatGround();

        // One of several open Shares: the next one costs more than Lime saw.
        BuyBothAtOnce(match, null, OrderRejection.PriceChanged);

        while (match.SharesOf(SideId.Cyan)!.Open > 1)
        {
            TestLand.RunSeconds(match, TestShares.WaitSeconds);
            Assert.Equal(OrderRejection.None, TestShares.Buy(match, SideId.Orange, SideId.Cyan));
            TestDebt.Give(match, SideId.Orange, 5000, []);
        }

        TestLand.RunSeconds(match, TestShares.WaitSeconds);
        BuyBothAtOnce(match, null, OrderRejection.ShareNotHeld);

        // Cyan's own last Share.
        while (match.SharesOf(SideId.Cyan)!.HeldBy(SideId.Cyan) > 1)
        {
            TestLand.RunSeconds(match, TestShares.WaitSeconds);
            Assert.Equal(OrderRejection.None, TestShares.Buy(match, SideId.Orange, SideId.Cyan, SideId.Cyan));
            TestDebt.Give(match, SideId.Orange, 5000, []);
        }

        TestLand.RunSeconds(match, TestShares.WaitSeconds);
        BuyBothAtOnce(match, SideId.Cyan, OrderRejection.ShareNotHeld);
    }

    /// <summary>
    /// Two Sides that hold each other's Shares pass Credits back and forth by overpaying for a building, and each sells its Shares while the other is rich.
    /// No rival pays more than the building counts for, so the seller's Worth, and with it the Shares, gain nothing.
    /// </summary>
    [Fact]
    public void SellingARivalABuildingNeverLiftsTheSharesItHolds()
    {
        Match match = TestBuyouts.OnFlatGround();
        EntityId building = match.AddBuilding(SideId.Orange, TestLand.Warehouse, Vector3.Zero);
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, 5);
        TestLand.RunSeconds(match, 1);
        Credits share = match.SharePricesOf(SideId.Orange)!.Value.Sale;

        // 400 Credits of Wood at half, and a Claim of 100.
        Assert.Equal(OrderRejection.PriceTooHigh, TestMatches.Order(match, SideId.Orange, MatchOrder.OfferBuilding(SideId.Orange, building, 301)).Rejection);
        Assert.Empty(match.ForSale);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.OfferBuilding(SideId.Orange, building, 300)).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.BuyBuilding(SideId.Cyan, building, 300)).Rejection);
        TestLand.RunSeconds(match, 1);

        Assert.Equal(share, match.SharePricesOf(SideId.Orange)!.Value.Sale);
    }

    [Fact]
    public void AHolderCantRefuseASaleAndGetsHalfOfTheDoublePrice()
    {
        Match match = TestShares.OnFlatGround();
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, SideId.Orange, SideId.Lime));
        Credits orange = TestLand.CreditsOf(match, SideId.Orange);
        Credits cyan = TestLand.CreditsOf(match, SideId.Cyan);
        Credits plain = TestShares.PriceOf(match, SideId.Lime, null);

        Assert.Equal(OrderRejection.None, TestShares.Buy(match, SideId.Cyan, SideId.Lime, SideId.Orange));

        Assert.Equal(cyan - (plain * 2), TestLand.CreditsOf(match, SideId.Cyan));
        Assert.Equal(orange + plain, TestLand.CreditsOf(match, SideId.Orange));
        SideShares shares = match.SharesOf(SideId.Lime)!;
        Assert.Equal((1, 0, 5), (shares.HeldBy(SideId.Cyan), shares.HeldBy(SideId.Orange), shares.Open));
        Assert.Equal(OrderRejection.InvalidOrder, TestShares.Buy(match, SideId.Cyan, SideId.Lime, SideId.Cyan));
    }

    [Fact]
    public void ABuyerWaitsBeforeTheNextShareOfTheSameSideOnly()
    {
        Match match = TestShares.OnFlatGround();
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, SideId.Cyan, SideId.Lime));

        Assert.Equal(OrderRejection.ShareWait, TestShares.Buy(match, SideId.Cyan, SideId.Lime));
        Assert.Equal(OrderRejection.ShareWait, TestShares.Buy(match, SideId.Cyan, SideId.Lime, SideId.Lime));
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, SideId.Cyan, SideId.Orange));
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, SideId.Orange, SideId.Lime));

        TestLand.RunSeconds(match, TestShares.WaitSeconds);
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, SideId.Cyan, SideId.Lime));
    }

    /// <summary>A rival's Shares pay it from what the Side sold since the last settlement, into Debt and past its limit if need be. Nobody else's do.</summary>
    [Fact]
    public void ASidePaysRivalsADividendFromItsSalesEvenIntoDebt()
    {
        Match match = TestShares.OnFlatGround(MatchFormat.TwoVsTwo);
        SideId partner = MatchFormats.Sides(MatchFormat.TwoVsTwo).Single(side => side != SideId.Cyan && MatchFormats.AreAllies(MatchFormat.TwoVsTwo, side, SideId.Cyan));
        SideId rival = MatchFormats.Sides(MatchFormat.TwoVsTwo).First(side => side != partner && side != SideId.Cyan);
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, rival, SideId.Cyan));
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, partner, SideId.Cyan));
        TestEconomy.RunToSettlement(match);

        TestDebt.Give(match, SideId.Cyan, 0, ShippedGoods.Of(wood: 30));
        Credits sold = match.Market!.EarnedBy(ShippedGoods.Wood, 30);
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Wood, 30));
        TestDebt.Give(match, SideId.Cyan, 0, []);
        Credits partnerBefore = TestLand.CreditsOf(match, partner);
        Credits rivalBefore = TestLand.CreditsOf(match, rival);

        TestEconomy.RunToSettlement(match);
        var dividend = new Credits(sold.Hundredths / 20);
        Assert.Equal(dividend, match.BooksOf(SideId.Cyan)!.Debt);
        Assert.Equal(default, match.DebtLimitOf(SideId.Cyan));
        Assert.Equal(rivalBefore + dividend, TestLand.CreditsOf(match, rival));
        Assert.Equal(partnerBefore, TestLand.CreditsOf(match, partner));

        // Those sales are paid for: without new ones there is no dividend.
        TestEconomy.RunToSettlement(match);
        Assert.Equal(rivalBefore + dividend, TestLand.CreditsOf(match, rival));
    }

    [Fact]
    public void SharesStayTenAndGoingRoundInACircleNeverEarns()
    {
        Match match = TestShares.OnFlatGround();
        var random = new Random(152);
        SideId[] sides = [SideId.Cyan, SideId.Orange, SideId.Lime];
        for (int i = 0; i < 300; i++)
        {
            SideId trader = sides[random.Next(3)];
            SideId of = sides[random.Next(3)];
            SideId? holder = random.Next(4) is > 0 and int one ? sides[one - 1] : null;
            Credits before = TestLand.CreditsOf(match, trader);
            if (random.Next(3) == 0)
            {
                TestShares.Sell(match, trader, of);
            }
            else if (TestShares.Buy(match, trader, of, holder) == OrderRejection.None && random.Next(2) == 0)
            {
                Assert.Equal(OrderRejection.None, TestShares.Sell(match, trader, of));
                Assert.True(TestLand.CreditsOf(match, trader) <= before);
            }

            Assert.All(sides, side => Assert.Equal(SideShares.Total, match.SharesOf(side)!.Open + sides.Sum(each => match.SharesOf(side)!.HeldBy(each))));
            TestMatches.RunTicks(match, random.Next(2 * TickRate.TicksPerSecond));
        }

        // Nobody is left with a Share they can't sell, their own included, and nobody can sell one they don't have.
        while (match.SharesOf(SideId.Lime)!.HeldBy(SideId.Lime) > 0)
        {
            Assert.Equal(OrderRejection.None, TestShares.Sell(match, SideId.Lime, SideId.Lime));
        }

        Assert.Equal(OrderRejection.ShareNotHeld, TestShares.Sell(match, SideId.Lime, SideId.Lime));
    }

    [Fact]
    public void EveryoneIsSentWhoHoldsTheSharesTheirPricesAndWhoTradedThem()
    {
        Match match = TestShares.OnFlatGround();
        TestShares.Buy(match, SideId.Cyan, SideId.Lime);
        TestShares.Buy(match, SideId.Orange, SideId.Lime, SideId.Cyan);
        TestShares.Sell(match, SideId.Lime, SideId.Lime);

        MatchView cyan = Decoded(match, Viewer.Of(SideId.Cyan));
        SideSharesView shares = cyan.SideOf(SideId.Lime)!.Shares!;

        Assert.Equal([3, 1, 6], new SideId?[] { SideId.Lime, SideId.Orange, null }.Select(holder => shares.Holders.Count(each => each == holder)));
        Assert.Equal(match.SharePricesOf(SideId.Lime), shares.Prices);
        Assert.InRange(shares.WaitTicks, 1, TestShares.WaitSeconds * TickRate.TicksPerSecond);
        Assert.Equal(0, cyan.SideOf(SideId.Orange)!.Shares!.WaitTicks);
        Assert.Equal(
            [(SideId.Cyan, SideId.Lime, null, true), (SideId.Orange, SideId.Lime, SideId.Cyan, true), (SideId.Lime, SideId.Lime, null, false)],
            cyan.Market!.Ticker.Cast<ShareTraded>().Select(entry => (entry.Side!.Value, entry.Of, entry.From, entry.IsPurchase)));
        Assert.Equal(cyan.Market.Ticker, Decoded(match, Viewer.Spectator).Market!.Ticker);
    }

    [Fact]
    public void AKeyframeKeepsTheSharesTheWaitAndTheSalesADividendIsDueOn()
    {
        Match match = TestShares.OnFlatGround();
        TestShares.Buy(match, SideId.Cyan, SideId.Lime);
        TestMatches.SetGoods(match, SideId.Lime, ShippedGoods.Of(wood: 30));
        TestEconomy.Sell(match, ShippedGoods.Wood, 30, SideId.Lime);
        Match restored = TestShares.OnFlatGround();
        restored.RestoreKeyframe(match.CaptureKeyframe());

        Assert.Equal(OrderRejection.ShareWait, TestShares.Buy(restored, SideId.Cyan, SideId.Lime));
        TestShares.Buy(match, SideId.Cyan, SideId.Lime);
        TestEconomy.RunToSettlement(match);
        TestEconomy.RunToSettlement(restored);
        Assert.Equal(match.ComputeStateHash(), restored.ComputeStateHash());
    }

    /// <summary>Orange and Lime order the same Share of Cyan in one tick: Orange gets it, and Lime is refused for <paramref name="refusal"/>.</summary>
    private static void BuyBothAtOnce(Match match, SideId? holder, OrderRejection refusal)
    {
        Credits price = TestShares.PriceOf(match, SideId.Cyan, holder);
        Credits lime = TestLand.CreditsOf(match, SideId.Lime);
        int held = match.SharesOf(SideId.Cyan)!.HeldBy(SideId.Orange);
        match.Submit(SideId.Orange, MatchOrder.BuyShare(SideId.Orange, SideId.Cyan, holder, price), default);
        match.Submit(SideId.Lime, MatchOrder.BuyShare(SideId.Lime, SideId.Cyan, holder, price), default);

        TickResult tick = ScenarioKeyframes.Step(match);

        Assert.Equal([OrderRejection.None, refusal], tick.Outcomes.Select(outcome => outcome.Rejection));
        Assert.Equal(held + 1, match.SharesOf(SideId.Cyan)!.HeldBy(SideId.Orange));
        Assert.Equal(lime, TestLand.CreditsOf(match, SideId.Lime));
    }

    private static MatchView Decoded(Match match, Viewer viewer) => MatchSnapshot.Decode(MatchSnapshot.Encode(Observer.Observe(match, viewer), [])).View;
}
