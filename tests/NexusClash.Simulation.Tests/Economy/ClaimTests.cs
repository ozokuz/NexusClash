using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Stakes, the Claims they take and the Charters that bring more.</summary>
public sealed class ClaimTests
{
    private static readonly Vector3 _spot = new(0.5f, 0f, 0.5f);

    [Fact]
    public void OfTwoStakesOnOneSpotInTheSameTickOnlyTheFirstSeatsStands()
    {
        Match match = TestLand.OnFlatGround();
        Broke(match);
        EntityId cyan = TestLand.WorkerAt(match, SideId.Cyan, _spot);
        EntityId orange = TestLand.WorkerAt(match, SideId.Orange, _spot);

        // Orange's Order comes first, but Sides act in Seat order and both Workers are there already.
        match.Submit(SideId.Orange, TestLand.StakeOrder(match, orange, TestMatches.Station, _spot));
        match.Submit(SideId.Cyan, TestLand.StakeOrder(match, cyan, TestMatches.Station, _spot));
        TickResult tick = ScenarioKeyframes.Step(match);
        TestMatches.RunTicks(match, 1);

        Assert.All(tick.Outcomes, outcome => Assert.True(outcome.Succeeded));
        Assert.Equal(SideId.Cyan, Assert.Single(match.Stakes).Side);
        Assert.Equal(1, match.ClaimsInUseOf(SideId.Cyan));
        Assert.Equal(0, match.ClaimsInUseOf(SideId.Orange));
        Assert.True(match.IsUnitIdle(orange));
    }

    [Fact]
    public void AStakeIsItsSidesUntilItExpiresAndThenAnyonesToPullOut()
    {
        Match match = TestLand.OnFlatGround();
        Broke(match);
        EntityId cyan = TestLand.WorkerAt(match, SideId.Cyan, _spot);
        EntityId orange = TestLand.WorkerAt(match, SideId.Orange, _spot);
        TestLand.Stake(match, cyan, TestMatches.Station, _spot);
        EntityId stake = Assert.Single(match.Stakes).Id;

        Assert.Equal(OrderRejection.StakeStillHeld, Pull(match, orange, stake).Rejection);
        Assert.Equal(OrderRejection.Staked, TestLand.Stake(match, orange, TestMatches.Station, _spot + new Vector3(2f, 0f, 0f)).Rejection);

        TestLand.RunSeconds(match, TestLand.StakeSeconds);
        Assert.True(Pull(match, orange, stake).Succeeded);
        TestMatches.RunTicks(match, 1);

        Assert.Empty(match.Stakes);
        Assert.Equal(0, match.ClaimsInUseOf(SideId.Cyan));
        Assert.True(TestLand.Stake(match, orange, TestMatches.Station, _spot).Succeeded);
        Assert.Equal(SideId.Orange, Assert.Single(match.Stakes).Side);
    }

    [Fact]
    public void AWorkerThatIsSentAwayFirstSetsNoStakeButOneThatLeavesAfterwardsLeavesItStanding()
    {
        Match match = TestLand.OnFlatGround();
        Broke(match);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(12f, 0f, 0f));

        Assert.True(TestLand.Stake(match, worker, TestMatches.Station, _spot).Succeeded);
        Assert.False(match.IsUnitIdle(worker));
        TestOrders.WalkTo(match, worker, new Vector3(16f, 0f, 0f));
        TestLand.RunSeconds(match, 1f);
        Assert.Empty(match.Stakes);

        TestLand.Stake(match, worker, TestMatches.Station, _spot);
        Assert.True(TestMatches.RunUntil(match, () => match.Stakes.Count > 0, 10f));
        TestOrders.WalkTo(match, worker, new Vector3(12f, 0f, 0f), 4f);
        Assert.Single(match.Stakes);
    }

    [Fact]
    public void AStakeTakesUpAClaimAndItsBuildingTakesItOver()
    {
        Match match = TestLand.OnFlatGround();
        EntityId worker = TestLand.WorkerAt(match, SideId.Cyan, _spot);

        // Without a stake the building is refused, and an HQ needs none.
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 60));
        Assert.Equal(OrderRejection.NeedsStake, TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _spot).Rejection);
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-16f, 0f, -16f));
        Assert.Equal(0, match.ClaimsInUseOf(SideId.Cyan));

        // The Side can't pay yet, so the stake stands by itself until it can.
        TestMatches.SetGoods(match, SideId.Cyan, []);
        TestLand.Stake(match, worker, TestMatches.Station, _spot);
        Assert.Equal(1, match.ClaimsInUseOf(SideId.Cyan));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 60));
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _spot).Succeeded);

        Assert.Empty(match.Stakes);
        Assert.Equal(1, match.ClaimsInUseOf(SideId.Cyan));
    }

    [Fact]
    public void AWorkerStartsTheBuildingAtOnceWhenItsSideCanPay()
    {
        Match match = TestLand.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 60));
        EntityId worker = TestLand.WorkerAt(match, SideId.Cyan, _spot);

        TestLand.Stake(match, worker, TestMatches.Station, _spot);

        Assert.True(TestMatches.RunUntil(match, () => match.Buildings.Any(building => building.Definition == TestMatches.Station && building.IsOperational), 20f));
        Assert.Empty(match.Stakes);
    }

    /// <summary>A card can make Charters dearer, in Credits and in Goods.</summary>
    [Fact]
    public void ACharterAtTheHqBringsClaimsAndTheLastOneIsTheLast()
    {
        PatentsRecord dearer = TestPatents.Patents(TestPatents.Card(TestPatents.First, new LowerSideCost(LoweredCost.Charters, 1500)));
        Match match = TestLand.OnFlatGround(definitions: TestLand.Definitions(economy: TestEconomy.Economy with { Patents = dearer }));
        Broke(match);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-20f, 0f, 0f));
        for (int i = 0; i < TestLand.OpeningClaims; i++)
        {
            TestLand.Stake(match, worker, TestMatches.Station, new Vector3(-18f + (4f * i), 0f, 0f));
            Assert.True(TestMatches.RunUntil(match, () => match.Stakes.Count > i, 10f));
        }

        Vector3 fourth = new(2f, 0f, 8f);
        Assert.Equal(OrderRejection.NoClaimFree, TestLand.Stake(match, worker, TestMatches.Station, fourth).Rejection);
        Assert.Equal(OrderRejection.NeedsHq, Raise(match));

        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-16f, 0f, 16f));
        Assert.Equal(OrderRejection.NotAffordable, Raise(match));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 20, ore: 20));
        Credits before = TestLand.CreditsOf(match, SideId.Cyan);
        Assert.Equal(OrderRejection.None, Raise(match));
        Assert.Equal(before - Credits.Of(100), TestLand.CreditsOf(match, SideId.Cyan));
        Assert.Equal(ShippedGoods.Of(wood: 10, ore: 20), TestMatches.GoodsOf(match, SideId.Cyan));
        Assert.Equal(TestLand.OpeningClaims + 2, match.ClaimsOf(SideId.Cyan));
        Assert.True(TestLand.Stake(match, worker, TestMatches.Station, fourth).Succeeded);

        match.GivePatent(TestPatents.First, SideId.Cyan);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(ore: 14));
        Assert.Equal(OrderRejection.NotAffordable, Raise(match));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(ore: 20));
        before = TestLand.CreditsOf(match, SideId.Cyan);
        Assert.Equal(OrderRejection.None, Raise(match));
        Assert.Equal(before - Credits.Of(300), TestLand.CreditsOf(match, SideId.Cyan));
        Assert.Equal(ShippedGoods.Of(ore: 5), TestMatches.GoodsOf(match, SideId.Cyan));
        Assert.Equal(OrderRejection.NoMoreCharters, Raise(match));
    }

    [Fact]
    public void TakingABuildingDownReturnsHalfItsCostAndTheClaimOnlyAfterAWhile()
    {
        Match match = TestLand.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, []);
        EntityId building = match.AddBuilding(SideId.Cyan, TestLand.Warehouse, _spot);

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, building).Succeeded);
        TestLand.RunSeconds(match, TestLand.TakeDownSeconds - 0.5f);
        Assert.Equal(1, match.ClaimsInUseOf(SideId.Cyan));
        TestLand.RunSeconds(match, 1f);

        Assert.Equal(0, match.ClaimsInUseOf(SideId.Cyan));
        Assert.Equal(ShippedGoods.Of(wood: 20), TestMatches.GoodsOf(match, SideId.Cyan));
    }

    private static void Broke(Match match)
    {
        TestMatches.SetGoods(match, SideId.Cyan, []);
        TestMatches.SetGoods(match, SideId.Orange, []);
    }

    private static OrderOutcome Pull(Match match, EntityId worker, EntityId stake) => TestOrders.For(match, MatchOrderKind.PullStake, [worker], stake);

    private static OrderRejection Raise(Match match) => TestMatches.Order(match, SideId.Cyan, MatchOrder.RaiseCharter(SideId.Cyan)).Rejection;
}
