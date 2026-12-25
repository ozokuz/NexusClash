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

    /// <summary>A third Side is sent the same to the byte whoever bought, but for the Worth, which everyone sees and may draw conclusions from.</summary>
    [Fact]
    public void NobodyIsSentWhoBoughtOrHoldsAScheme()
    {
        byte[] SentAfterSaleTo(SideId buyer)
        {
            Match match = TestSchemes.OnFlatGround();
            Assert.Equal(OrderRejection.None, TestSchemes.Buy(match, buyer));
            Assert.NotEmpty(TestDeals.Seen(match, buyer).SideOf(buyer)!.Pocket!.Held);
            Assert.NotEmpty(TestDeals.Seen(match, null).SideOf(buyer)!.Pocket!.Held);
            MatchView view = Observer.Observe(match, Viewer.Of(SideId.Lime));
            return MatchSnapshot.Encode(view with { Sides = [.. view.Sides.Select(side => side with { Worth = null, Shares = null })] }, []);
        }

        byte[] sent = SentAfterSaleTo(SideId.Cyan);
        Assert.Equal(sent, SentAfterSaleTo(SideId.Orange));
        MatchView seen = MatchSnapshot.Decode(sent).View;
        Assert.Null(Assert.IsType<SchemeSold>(Assert.Single(seen.Market!.Ticker)).Side);
        Assert.Equal(TestSchemes.Schemes.Offers - 1, seen.BackMarket!.Slots.Count(slot => slot.Scheme != null));
    }
}
