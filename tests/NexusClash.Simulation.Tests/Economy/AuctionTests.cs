using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>The Auction House: what it sells and when, who gets the lot, and where the Credits go.</summary>
public sealed class AuctionTests
{
    /// <summary>Half of a bid of 60 leaves the match; the other half is shared evenly by whoever didn't win, so one loser alone gets all 30.</summary>
    [Theory]
    [InlineData(MatchFormat.OneVsOne, 30)]
    [InlineData(MatchFormat.FreeForAllThree, 15)]
    public void TheWinnerGetsThePatentAndTheOthersShareHalfOfItsBid(MatchFormat format, int share)
    {
        Match match = TestPatents.OnFlatGround(format);
        DefinitionId announced = TestDeals.Seen(match, SideId.Orange).AuctionHouse!.Upcoming[0].Patent!.Value;
        TestPatents.RunToAuction(match);
        Dictionary<SideId, Credits> before = Purses(match);

        TestPatents.BidUpTo(match, SideId.Cyan, SideId.Orange, 60);
        Assert.Equal(before, Purses(match));
        TestPatents.RunToEndOfAuction(match);

        PatentHolding held = Assert.Single(match.AuctionHouse!.Patents);
        Assert.Equal((announced, SideId.Cyan), (held.Patent, held.Owner));
        foreach ((SideId side, Credits had) in before)
        {
            Assert.Equal(had + Credits.Of(side == SideId.Cyan ? -60 : share), TestLand.CreditsOf(match, side));
        }
    }

    [Fact]
    public void ALateBidAddsTimeForTheNextOneAndAnEarlyOneDoesNot()
    {
        Match match = TestPatents.OnFlatGround();
        Auction auction = TestPatents.RunToAuction(match);
        TestPatents.Bid(match, SideId.Cyan);
        Assert.Equal(auction.EndsAt, match.AuctionHouse!.Current!.EndsAt);

        TestMatches.RunTicks(match, (int)(auction.EndsAt - match.Tick) - 1);
        long bidAt = match.Tick;
        Assert.Equal(OrderRejection.None, TestPatents.Bid(match, SideId.Orange));

        Assert.Equal(bidAt + (TestPatents.BidSeconds * TickRate.TicksPerSecond), match.AuctionHouse.Current!.EndsAt);
        TestPatents.RunToEndOfAuction(match);
        Assert.Equal(SideId.Orange, Assert.Single(match.AuctionHouse.Patents).Owner);
        Assert.Equal(OrderRejection.AuctionOver, TestMatches.Order(match, SideId.Cyan, MatchOrder.Bid(SideId.Cyan, auction.Id, Credits.Of(40))).Rejection);
    }

    /// <summary>Both saw 20 asked for and pressed the key at once: the first Order counts, and the other agreed to no more than it named.</summary>
    [Fact]
    public void OfTwoBidsInOneTickTheFirstCountsAndTheOtherIsRefused()
    {
        Match match = TestPatents.OnFlatGround();
        TestPatents.RunToAuction(match);
        match.Submit(SideId.Orange, TestPatents.BidOrder(match, SideId.Orange));
        match.Submit(SideId.Cyan, TestPatents.BidOrder(match, SideId.Cyan));

        TickResult tick = match.Step();

        Assert.Equal([OrderRejection.None, OrderRejection.Outbid], tick.Outcomes.Select(outcome => outcome.Rejection));
        Assert.Equal((SideId.Orange, Credits.Of(20)), (match.AuctionHouse!.Current!.Leader!.Value, match.AuctionHouse.Current.Bid));
        Assert.Equal(OrderRejection.AlreadyLeading, TestPatents.Bid(match, SideId.Orange));
    }

    /// <summary>Property of 100 for a Claim lets a Side owe 50. What its bid needs it can't spend on anything else until somebody outbids it.</summary>
    [Fact]
    public void ABidMayTakeASideIntoDebtUpToItsLimitAndIsSpokenForUntilItIsOutbid()
    {
        Match match = TestPatents.OnFlatGround();
        TestDebt.Give(match, SideId.Cyan, 10, ShippedGoods.Of(crystal: 5));
        Credits most = TestLand.CreditsOf(match, SideId.Cyan) + match.DebtLimitOf(SideId.Cyan);
        Assert.InRange(most.Hundredths, Credits.Of(60).Hundredths, Credits.Of(79).Hundredths);
        TestPatents.RunToAuction(match);

        TestPatents.BidUpTo(match, SideId.Cyan, SideId.Orange, 60);
        Assert.Equal(OrderRejection.DebtLimitReached, TestEconomy.Buy(match, ShippedGoods.Ore, 5));
        Assert.Equal(OrderRejection.None, TestPatents.Bid(match, SideId.Orange));
        Assert.Equal(OrderRejection.DebtLimitReached, TestPatents.Bid(match, SideId.Cyan));
        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, ShippedGoods.Ore, 1));

        TestDebt.Give(match, SideId.Cyan, 10, ShippedGoods.Of(crystal: 5));
        TestPatents.RunToEndOfAuction(match);
        TestPatents.RunToAuction(match);
        TestPatents.BidUpTo(match, SideId.Cyan, SideId.Orange, 60);
        Credits had = TestLand.CreditsOf(match, SideId.Cyan);
        TestPatents.RunToEndOfAuction(match);
        Assert.True(match.BooksOf(SideId.Cyan)!.Debt > default(Credits));
        Assert.InRange((had - TestLand.CreditsOf(match, SideId.Cyan)).Hundredths, Credits.Of(60).Hundredths, Credits.Of(65).Hundredths);
    }

    /// <summary>What nobody wants goes back and may come again. A Claim is sold right after the Patent of the same time.</summary>
    [Fact]
    public void WhatNobodyBidsForStaysUnsoldAndTheNextLotComesAllTheSame()
    {
        Match match = TestPatents.OnFlatGround(patents: TestPatents.Patents(TestPatents.Card(TestPatents.First, new LowerSideCost(LoweredCost.Interest, 500))));
        Dictionary<SideId, Credits> before = Purses(match);
        TestPatents.RunToAuction(match);
        Assert.Null(match.AuctionHouse!.Upcoming[0].Patent);
        TestPatents.RunToEndOfAuction(match);

        Assert.Empty(match.AuctionHouse.Patents);
        Assert.Equal(before, Purses(match));
        Assert.Equal([(LotKind.Patent, (DefinitionId?)TestPatents.First), (LotKind.Claim, null)], match.AuctionHouse.Upcoming.Select(lot => (lot.Kind, lot.Patent)));

        Assert.Equal(LotKind.Patent, TestPatents.RunToAuction(match).Kind);
        TestPatents.RunToEndOfAuction(match);
        Assert.Equal(LotKind.Claim, TestPatents.RunToAuction(match).Kind);
        TestPatents.Bid(match, SideId.Lime);
        TestPatents.RunToEndOfAuction(match);
        Assert.Equal([TestLand.OpeningClaims, TestLand.OpeningClaims, TestLand.OpeningClaims + 1], MatchFormats.Sides(match.Settings.Format).Select(match.ClaimsOf));
        Assert.Empty(match.AuctionHouse.Upcoming);
    }

    /// <summary>A partner of the winner gets nothing, or a Team would pay a quarter less; a Branch gets nothing, as it shares the purse of its owner.</summary>
    [Fact]
    public void OnlySidesOfOtherTeamsWithAPurseOfTheirOwnShareTheBid()
    {
        Match teams = TestPatents.OnFlatGround(MatchFormat.TwoVsTwo);
        IReadOnlyList<SideId> own = MatchFormats.AlliesOf(MatchFormat.TwoVsTwo, SideId.Cyan);
        TestPatents.RunToAuction(teams);
        Dictionary<SideId, Credits> before = Purses(teams);
        TestPatents.BidUpTo(teams, SideId.Cyan, MatchFormats.Sides(MatchFormat.TwoVsTwo).First(side => !own.Contains(side)), 60);
        Assert.Equal(OrderRejection.AlreadyLeading, TestPatents.Bid(teams, own.Single(side => side != SideId.Cyan)));
        TestPatents.RunToEndOfAuction(teams);
        Assert.All(MatchFormats.Sides(MatchFormat.TwoVsTwo), side => Assert.Equal(
            before[side] + Credits.Of(side == SideId.Cyan ? -60 : own.Contains(side) ? 0 : 15), TestLand.CreditsOf(teams, side)));

        Match match = TestPatents.OnFlatGround();
        TestBuyouts.BuyOut(match, SideId.Cyan, SideId.Lime);
        TestPatents.RunToAuction(match);
        before = Purses(match);
        TestPatents.BidUpTo(match, SideId.Cyan, SideId.Orange, 60);
        Assert.Equal(OrderRejection.IsBranch, TestMatches.Order(match, SideId.Cyan, MatchOrder.Bid(SideId.Lime, match.AuctionHouse!.Current!.Id, match.NextBid)).Rejection);
        TestPatents.RunToEndOfAuction(match);
        Assert.Equal((before[SideId.Cyan] - Credits.Of(60), before[SideId.Orange] + Credits.Of(30)), (TestLand.CreditsOf(match, SideId.Cyan), TestLand.CreditsOf(match, SideId.Orange)));
    }

    /// <summary>Whoever bids with whomever: all purses together never hold more after an auction than before, and nobody can look poorer or richer than it is while it leads.</summary>
    [Theory]
    [InlineData(1, MatchFormat.FreeForAllFour)]
    [InlineData(2, MatchFormat.TwoVsTwo)]
    public void BiddingMakesNoCreditsAndMovesNoWorthBeforeTheLotIsSold(int seed, MatchFormat format)
    {
        Random random = new(seed);
        SideId[] sides = [.. MatchFormats.Sides(format)];
        Match match = TestPatents.OnFlatGround(format, edit: economy => economy with { SettlementSeconds = 1000 });
        while (match.AuctionHouse!.Upcoming.Count > 0)
        {
            Auction auction = TestPatents.RunToAuction(match);
            long before = sides.Sum(side => TestLand.CreditsOf(match, side).Hundredths);
            Credits[] worths = [.. sides.Select(side => match.WorthOf(side)!.Value.Worth)];
            for (int i = random.Next(1, 30); i > 0; i--)
            {
                TestPatents.Bid(match, sides[random.Next(sides.Length)]);
            }

            TestLand.RunSeconds(match, 1);
            Assert.Equal(worths, sides.Select(side => match.WorthOf(side)!.Value.Worth));
            Credits bid = match.AuctionHouse.Current!.Bid;
            TestPatents.RunToEndOfAuction(match);
            long after = sides.Sum(side => TestLand.CreditsOf(match, side).Hundredths);
            Assert.InRange(before - after, bid.Hundredths / 2, bid.Hundredths);
            Assert.NotEqual(auction.Id, match.AuctionHouse.Current?.Id);
        }
    }

    /// <summary>Its buyer agreed to nothing, so the bid of a Side that is bought falls, and the others get time to start again.</summary>
    [Fact]
    public void TheBidOfASideThatIsBoughtFalls()
    {
        Match match = TestPatents.OnFlatGround(patents: TestPatents.Plain with { Lots = [new LotRecord(60, LotKind.Patent)], OpenSeconds = 30 });
        TestMatches.RunUntil(match, () => match.Tick >= 45 * TickRate.TicksPerSecond, 60f);
        TestBuyouts.Hold(match, SideId.Lime, SideId.Orange, 5);
        TestPatents.RunToAuction(match);
        TestPatents.BidUpTo(match, SideId.Orange, SideId.Cyan, 100);
        TestBuyouts.BuyOut(match, SideId.Lime, SideId.Orange);

        Auction auction = match.AuctionHouse!.Current!;
        Assert.Equal((null, default(Credits), Credits.Of(20)), (auction.Leader, auction.Bid, match.NextBid));
        Assert.Equal(OrderRejection.None, TestPatents.Bid(match, SideId.Cyan));
        TestPatents.RunToEndOfAuction(match);
        Assert.Equal(SideId.Cyan, Assert.Single(match.AuctionHouse.Patents).Owner);
    }

    private static Dictionary<SideId, Credits> Purses(Match match) => MatchFormats.Sides(match.Settings.Format).ToDictionary(side => side, side => TestLand.CreditsOf(match, side));
}
