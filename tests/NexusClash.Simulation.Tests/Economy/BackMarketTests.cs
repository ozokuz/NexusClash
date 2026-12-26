using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>The stall that sells Schemes: what it has, what it asks, and who is told.</summary>
public sealed class BackMarketTests
{
    [Fact]
    public void WhatOneSideBuysIsGoneForAllUntilSomethingElseTakesItsPlace()
    {
        Match match = TestSchemes.OnFlatGround();
        Assert.All(match.BackMarket!.Slots, slot => Assert.NotNull(slot.Scheme));
        StallSlot first = match.BackMarket.Slots[0];

        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.BuyScheme(SideId.Cyan, first.Offer)).Rejection);
        Assert.Equal(OrderRejection.SchemeGone, TestMatches.Order(match, SideId.Orange, MatchOrder.BuyScheme(SideId.Orange, first.Offer)).Rejection);

        Assert.Equal([first.Scheme!.Value], match.BackMarket.PocketOf(SideId.Cyan).Select(held => held.Scheme));
        Assert.Null(match.BackMarket.Slots[0].Scheme);
        TestLand.RunSeconds(match, TestSchemes.RefillSeconds);
        Assert.NotNull(match.BackMarket.Slots[0].Scheme);
        Assert.NotEqual(first.Offer, match.BackMarket.Slots[0].Offer);
    }

    [Fact]
    public void ASideHoldsOnlySoManyAndPaysNothingForOneItCantGet()
    {
        Match match = TestSchemes.OnFlatGround();
        for (int i = 0; i < TestSchemes.Schemes.MostHeld; i++)
        {
            Assert.Equal(OrderRejection.None, TestSchemes.Buy(match, SideId.Cyan));
        }

        Credits before = TestLand.CreditsOf(match, SideId.Cyan);
        Assert.Equal(OrderRejection.PocketFull, TestSchemes.Buy(match, SideId.Cyan));
        TestDebt.Give(match, SideId.Orange, 0, []);
        Assert.Equal(OrderRejection.DebtLimitReached, TestSchemes.Buy(match, SideId.Orange));

        Assert.Equal(before, TestLand.CreditsOf(match, SideId.Cyan));
        Assert.Empty(match.BackMarket!.PocketOf(SideId.Orange));
    }

    /// <summary>The test stall asks half as much again of the richest and half of the poorest; while two are even at an end, neither is it.</summary>
    [Fact]
    public void TheMostValuableSidePaysMoreAndTheLeastValuableLess()
    {
        Match match = TestSchemes.OnFlatGround();
        Assert.Equal([1000, 1000, 1000], Asked(match));

        TestDebt.Give(match, SideId.Cyan, 9000, []);
        TestDebt.Give(match, SideId.Lime, 1000, []);
        TestLand.RunSeconds(match, 1);
        Assert.Equal([1500, 1000, 500], Asked(match));

        Assert.Equal(OrderRejection.None, TestSchemes.Buy(match, SideId.Lime, TestSchemes.Stop));
        Assert.Equal(Credits.Of(1000 - 70), TestLand.CreditsOf(match, SideId.Lime));

        static int[] Asked(Match match) => [.. MatchFormats.Sides(match.Settings.Format).Select(match.SchemePricePerMilleOf)];
    }

    /// <summary>A third Side is sent the same to the byte whoever bought, on Debt or not, and whoever then played it: the Worth and the Debt that everyone sees show neither.</summary>
    [Theory]
    [InlineData(5000)]
    [InlineData(-100)]
    public void NobodyIsSentWhoBoughtOrPlayedAScheme(int credits)
    {
        byte[][] SentAfterSaleTo(SideId buyer)
        {
            Match match = TestSchemes.OnFlatGround(MatchFormat.FreeForAllFour);
            foreach (SideId side in MatchFormats.Sides(MatchFormat.FreeForAllFour))
            {
                TestDebt.Give(match, side, credits, ShippedGoods.Of(ore: 50, wood: 50));
            }

            TestLand.RunSeconds(match, 1);
            EntityId target = TestSchemes.Factory(match, SideId.Magenta, default);
            TestMatches.SetGoods(match, SideId.Magenta, ShippedGoods.Of(ore: 50, wood: 50));
            Assert.Equal(OrderRejection.None, TestSchemes.Buy(match, buyer, TestSchemes.Stop));
            Assert.NotEmpty(TestDeals.Seen(match, buyer).SideOf(buyer)!.Pocket!.Held);
            Assert.NotEmpty(TestDeals.Seen(match, null).SideOf(buyer)!.Pocket!.Held);

            // Past a settlement, where a Debt costs interest.
            TestLand.RunSeconds(match, 61);
            byte[] bought = MatchSnapshot.Encode(Observer.Observe(match, Viewer.Of(SideId.Lime)), []);
            Assert.Equal(OrderRejection.None, TestSchemes.Play(match, buyer, TestSchemes.Stop, target));
            TestLand.RunSeconds(match, 5);
            return [bought, MatchSnapshot.Encode(Observer.Observe(match, Viewer.Of(SideId.Lime)), [])];
        }

        byte[][] sent = SentAfterSaleTo(SideId.Cyan);
        Assert.Equal(sent, SentAfterSaleTo(SideId.Orange));
        MatchView seen = MatchSnapshot.Decode(sent[1]).View;
        Assert.Null(Assert.IsType<SchemeSold>(Assert.Single(seen.Market!.Ticker, entry => entry is SchemeSold)).Side);
    }

    /// <summary>Not even the interest on what nobody was to know of.</summary>
    [Fact]
    public void NothingIsKeptFromAnybodyOnceTheLastSchemeIsUsed()
    {
        Match match = TestSchemes.OnFlatGround();
        EntityId target = TestSchemes.Factory(match, SideId.Orange, default);
        TestDebt.Give(match, SideId.Cyan, -100, ShippedGoods.Of(ore: 50, wood: 50));
        TestSchemes.Buy(match, SideId.Cyan, TestSchemes.Stop);
        Assert.Equal(OrderRejection.None, TestSchemes.Play(match, SideId.Cyan, TestSchemes.Stop, target));

        TestEconomy.RunToSettlement(match);
        TestLand.RunSeconds(match, 1);

        SideView cyan = TestDeals.Seen(match, SideId.Lime).SideOf(SideId.Cyan)!;
        Assert.Equal(match.BooksOf(SideId.Cyan)!.Debt, cyan.Worth!.Debt);
    }

    /// <summary>Once it is used up, what it cost leaves the Worth with the next settlement, when so much else changes.</summary>
    [Fact]
    public void WhatASchemeCostLeavesTheWorthWithTheSettlementAfterItWasPlayed()
    {
        Match match = TestSchemes.OnFlatGround();
        EntityId target = TestSchemes.Factory(match, SideId.Orange, default);
        TestSchemes.Buy(match, SideId.Cyan, TestSchemes.Stop);
        TestLand.RunSeconds(match, 61);
        Assert.Equal(Credits.Of(5000), WorthOf(match));
        Assert.Equal(OrderRejection.None, TestSchemes.Play(match, SideId.Cyan, TestSchemes.Stop, target));

        // It is played two seconds after a settlement.
        TestLand.RunSeconds(match, TestEconomy.SettlementSeconds - 3);
        Assert.Equal(Credits.Of(5000), WorthOf(match));
        TestLand.RunSeconds(match, 2);
        Assert.Equal(Credits.Of(5000 - 140), WorthOf(match));

        static Credits WorthOf(Match match) => TestDeals.Seen(match, SideId.Lime).SideOf(SideId.Cyan)!.Worth!.Worth;
    }
}
