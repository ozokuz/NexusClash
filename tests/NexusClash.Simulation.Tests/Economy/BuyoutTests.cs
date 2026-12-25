using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Final Calls, what a buyout moves and what it leaves, and how a match won by buyouts ends.</summary>
public sealed class BuyoutTests
{
    private static readonly SideId[] _sides = [SideId.Cyan, SideId.Orange, SideId.Lime];

    /// <summary>Two Sides hold five Shares of each other and take the sixth in one tick. The one whose Order came first buys the other, whose own Final Call is gone with its Shares.</summary>
    [Theory]
    [InlineData(SideId.Cyan, SideId.Orange)]
    [InlineData(SideId.Orange, SideId.Cyan)]
    public void OfTwoSidesThatBuyEachOtherInTheSameTickTheFirstToRingTheBellDoes(SideId first, SideId second)
    {
        Match match = TestBuyouts.OnFlatGround();
        TestBuyouts.Hold(match, first, second, 5);
        TestBuyouts.Hold(match, second, first, 5);
        TestLand.RunSeconds(match, TestShares.WaitSeconds);
        match.Submit(first, MatchOrder.BuyShare(first, second, null, Credits.Of(5000)));
        match.Submit(second, MatchOrder.BuyShare(second, first, null, Credits.Of(5000)));
        TestMatches.RunTicks(match, 1);
        Assert.Equal(2, match.FinalCalls.Count);
        Assert.Equal(match.FinalCalls[0].EndsAt, match.FinalCalls[1].EndsAt);

        TestLand.RunSeconds(match, TestBuyouts.FinalCallSeconds);

        Assert.Equal((second, first), Assert.Single(match.Buyouts.Select(buyout => (buyout.Side, buyout.Buyer))));
        Assert.Empty(match.FinalCalls);
        Assert.Equal((10, 10), (match.SharesOf(first)!.HeldBy(first), match.SharesOf(second)!.HeldBy(first)));
        Assert.False(match.IsDefeated(first));
    }

    [Fact]
    public void ABuyoutPaysTheOtherHoldersAndMakesNoCreditsAndNoShares()
    {
        Match match = TestBuyouts.OnFlatGround();
        TestBuyouts.Hold(match, SideId.Lime, SideId.Orange, 2);
        TestBuyouts.Hold(match, SideId.Orange, SideId.Lime, 1);
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, 4);
        for (int i = 0; i < 2; i++)
        {
            TestLand.RunSeconds(match, TestShares.WaitSeconds);
            Assert.Equal(OrderRejection.None, TestShares.Buy(match, SideId.Cyan, SideId.Orange, SideId.Orange));
        }

        TestLand.RunSeconds(match, TestBuyouts.FinalCallSeconds - 1);
        Credits lime = TestLand.CreditsOf(match, SideId.Lime);
        long all = _sides.Sum(side => TestLand.CreditsOf(match, side).Hundredths);
        Credits plain = TestShares.PriceOf(match, SideId.Orange, null);

        TestLand.RunSeconds(match, 1);

        Assert.True(match.IsBranch(SideId.Orange));
        Assert.Equal(lime + (plain * 2), TestLand.CreditsOf(match, SideId.Lime));
        Assert.Equal(all, new[] { SideId.Cyan, SideId.Lime }.Sum(side => TestLand.CreditsOf(match, side).Hundredths));
        Assert.Equal(10, match.SharesOf(SideId.Orange)!.HeldBy(SideId.Cyan));
        Assert.Equal((1, 0), (match.SharesOf(SideId.Lime)!.HeldBy(SideId.Cyan), match.SharesOf(SideId.Lime)!.HeldBy(SideId.Orange)));
        Assert.All(_sides, side => Assert.Equal(SideShares.Total, match.SharesOf(side)!.Holders.Count));
        Assert.Equal(OrderRejection.InvalidOrder, TestShares.Buy(match, SideId.Lime, SideId.Orange, SideId.Cyan));
    }

    /// <summary>The Branch keeps its Goods, its room and its Upkeep. Its Credits and Claims are its owner's, and count there once.</summary>
    [Fact]
    public void ABranchWorksForItsOwnerFromAStockpileOfItsOwn()
    {
        Match match = TestBuyouts.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(12f, 0f, 12f));
        match.AddBuilding(SideId.Cyan, TestLand.Warehouse, new Vector3(-12f, 0f, -12f));
        for (int i = 0; i < 4; i++)
        {
            match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(i * 2f, 0f, 16f));
        }

        TestBuyouts.BuyOut(match, SideId.Cyan, SideId.Orange);
        Assert.Equal((2 * TestLand.OpeningClaims, 2), (match.ClaimsOf(SideId.Cyan), match.ClaimsInUseOf(SideId.Cyan)));

        TestEconomy.RunToSettlement(match);
        TestDebt.Give(match, SideId.Cyan, 1000, ShippedGoods.Of(wood: 30));
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 30));
        TestLand.RunSeconds(match, 1);
        WorthBreakdown worth = match.WorthOf(SideId.Cyan)!.Value;
        Assert.Equal(Credits.Of(1000), worth.Credits);
        Assert.Equal(Credits.Of(200), worth.Claims);
        // Two Warehouses of 40 Wood at half of 10 each, and 60 Wood sold in one go: the second 30 bring less than the first.
        Assert.Equal(Credits.Of(400), worth.Buildings);
        Assert.Equal(match.Market!.EarnedBy(ShippedGoods.Wood, 60), worth.Stockpile);
        Assert.Null(match.WorthOf(SideId.Orange));

        Credits earned = match.Market.EarnedBy(ShippedGoods.Wood, 10);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.SellGood(SideId.Orange, ShippedGoods.Wood, 10)).Rejection);
        Assert.Equal(Credits.Of(1000) + earned, TestLand.CreditsOf(match, SideId.Cyan));

        TestEconomy.RunToSettlement(match);
        Assert.Equal((30, 18), (TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Wood], TestMatches.GoodsOf(match, SideId.Orange)[ShippedGoods.Wood]));
    }

    [Fact]
    public void ABranchTakesOrdersFromItsOwnerOnlyAndGetsNothingNew()
    {
        Match match = TestBuyouts.OnFlatGround();
        EntityId warehouse = match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(12f, 0f, 12f));
        EntityId worker = TestLand.WorkerAt(match, SideId.Orange, Vector3.Zero);
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 60));
        MatchOrder sale = MatchOrder.SellGood(SideId.Orange, ShippedGoods.Wood, 1);
        Assert.Equal(OrderRejection.NotOwned, TestMatches.Order(match, SideId.Cyan, sale).Rejection);

        TestBuyouts.BuyOut(match, SideId.Cyan, SideId.Orange);

        Assert.Equal(OrderRejection.SideDefeated, TestMatches.Order(match, SideId.Orange, sale).Rejection);
        Assert.Equal(OrderRejection.NotOwned, TestMatches.Order(match, SideId.Lime, sale).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, sale).Rejection);
        Assert.Equal(OrderRejection.IsBranch, TestMatches.Order(match, SideId.Cyan, TestLand.StakeOrder(match, worker, TestLand.Warehouse, Vector3.Zero)).Rejection);
        Assert.Equal(OrderRejection.IsBranch, TestMatches.Order(match, SideId.Cyan, MatchOrder.Surrender(SideId.Orange)).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.ForBuilding(MatchOrderKind.Demolish, SideId.Orange, warehouse)).Rejection);

        // The Branch goes along when its owner is bought.
        TestBuyouts.BuyOut(match, SideId.Lime, SideId.Cyan);
        Assert.Equal([SideId.Cyan, SideId.Orange, SideId.Lime], match.Control.SidesOf(SideId.Lime));
        Assert.Empty(match.Control.SidesOf(SideId.Cyan));
    }

    /// <summary>During a Final Call giving up hands everything to the buyer; at any other time the base goes, and so does the Side from everybody's Shares. An HQ decides nothing.</summary>
    [Fact]
    public void WhoSurrendersInAFinalCallIsBoughtAtOnce()
    {
        Match match = TestBuyouts.OnFlatGround(MatchFormat.FreeForAllFour);
        EntityId hq = match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(12f, 0f, 12f));
        match.AddBuilding(SideId.Lime, TestLand.Warehouse, new Vector3(-12f, 0f, 12f));
        match.DealDamage(hq, match.GetBuilding(hq).Hp, EntityId.None);
        TestMatches.RunTicks(match, 1);
        Assert.Equal(0, match.CountFinishedHqs(SideId.Orange));
        Assert.False(match.IsDefeated(SideId.Orange));

        TestBuyouts.Hold(match, SideId.Lime, SideId.Cyan, 2);
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Lime, 1);
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, 6);
        TestMatches.Order(match, SideId.Orange, MatchOrder.Surrender(SideId.Orange));
        Assert.Equal(SideId.Cyan, match.OwnerOf(SideId.Orange));

        TestMatches.Order(match, SideId.Lime, MatchOrder.Surrender(SideId.Lime));
        Assert.True(match.IsOutOfPlay(SideId.Lime));
        Assert.DoesNotContain(match.Buildings, building => building.Side == SideId.Lime && building.IsAlive);
        Assert.Equal((6, 0), (match.SharesOf(SideId.Cyan)!.Open, match.SharesOf(SideId.Lime)!.HeldBy(SideId.Cyan)));
        Assert.False(match.Outcome.IsOver);

        TestMatches.Order(match, SideId.Magenta, MatchOrder.Surrender(SideId.Magenta));
        Assert.Equal((new TeamId(0), MatchEndReason.Surrendered), (match.Outcome.WinningTeam, match.Outcome.EndReason));
    }

    [Fact]
    public void TheClosingBellPlacesTheSidesByWorthAndATakenShareGetsCheaperTowardsIt()
    {
        Match match = TestBuyouts.OnFlatGround(economy: TestBuyouts.Economy with
        {
            Shares = TestShares.Shares with { LatePrices = [new LateSharePriceRecord(20, 1500), new LateSharePriceRecord(30, 1000)] },
            Buyouts = TestBuyouts.Buyouts with { ClosingBellSeconds = 40 },
        });
        TestDebt.Give(match, SideId.Cyan, 1000, []);
        TestDebt.Give(match, SideId.Lime, 9000, []);
        int[] held = new int[3];
        for (int i = 0; i < 3; i++)
        {
            TestLand.RunSeconds(match, 10);
            SharePrices prices = match.SharePricesOf(SideId.Lime)!.Value;
            held[i] = (int)(prices.Held.Hundredths * 100 / prices.Open.Hundredths);
        }

        Assert.Equal([200, 150, 100], held);
        TestLand.RunSeconds(match, 9);

        Assert.Equal((true, new TeamId(2), MatchEndReason.ClosingBell), (match.Outcome.IsOver, match.Outcome.WinningTeam, match.Outcome.EndReason));
        Assert.Equal([SideId.Cyan, SideId.Orange], match.Outcome.DefeatGroups.Select(group => Assert.Single(group)));
        Assert.Equal(40 * TickRate.TicksPerSecond, match.Tick);
    }
}
