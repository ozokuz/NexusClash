using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Units;

/// <summary>A Station that gathers around any Deposit (<see cref="BuildingRecord.GathersAroundDeposits"/>): the Keepers' Press.</summary>
public sealed class HoneyTests
{
    private static readonly Vector3 _pressAt = new(-6.5f, 0f, 0.5f);

    [Theory]
    [InlineData("wood")]
    [InlineData("ore")]
    [InlineData("crystal")]
    public void WorkersGatherHoneyAtADepositOfAnyRawResourceUntilItIsGone(string good)
    {
        Match match = NewMatch();
        EntityId press = match.AddBuilding(SideId.Cyan, TestKeepers.Press, _pressAt);
        EntityId deposit = match.AddDeposit(new DefinitionId(good), _pressAt + new Vector3(6f, 0f, 0f), 30);
        EntityId keeper = SendTo(match, press);

        Assert.True(TestMatches.RunUntil(match, () => HoneyOf(match) >= 10, 25f));
        Assert.Equal(TestKeepers.Goods(honey: 10), TestMatches.GoodsOf(match, SideId.Cyan));
        Assert.Equal(30, match.GetDeposit(deposit).RemainingYield);

        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(keeper).Gathering!.CargoAmount >= 3, 20f));
        match.ExtractFromDeposit(deposit, 30);
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(keeper), 15f));
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);

        // It brings home what it had, and there is no more to get.
        Assert.InRange(HoneyOf(match), 13, 14);
        Assert.Equal(GatheringPhase.Idle, match.GetUnit(keeper).Gathering!.Phase);
    }

    [Fact]
    public void PressesAndAStationShareADepositAndOnlyTheStationTakesFromIt()
    {
        Match match = NewMatch();
        EntityId press = match.AddBuilding(SideId.Cyan, TestKeepers.Press, _pressAt);
        EntityId second = match.AddBuilding(SideId.Cyan, TestKeepers.Press, _pressAt + new Vector3(12f, 0f, 0f));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _pressAt + new Vector3(6f, 0f, 6f));
        EntityId deposit = match.AddDeposit(ShippedGoods.Wood, _pressAt + new Vector3(6f, 0f, 0f), 100);
        EntityId[] keepers = [SendTo(match, press), SendTo(match, second), SendTo(match, station)];

        TestMatches.RunTicks(match, 40 * TickRate.TicksPerSecond);

        int cut = TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Wood] + match.GetUnit(keepers[2]).Gathering!.CargoAmount;
        Assert.InRange(cut, 20, 50);
        Assert.Equal(100 - cut, match.GetDeposit(deposit).RemainingYield);
        Assert.True(HoneyOf(match) >= 40);
    }

    [Fact]
    public void APressTooFarFromEveryDepositGathersNothing()
    {
        Match match = NewMatch();
        EntityId press = match.AddBuilding(SideId.Cyan, TestKeepers.Press, _pressAt);
        match.AddDeposit(ShippedGoods.Ore, _pressAt + new Vector3(match.Definitions.Rules.ResourceStationDepositRange + 1f, 0f, 0f), 30);
        EntityId keeper = match.SpawnUnit(SideId.Cyan, TestKeepers.Keeper, Vector3.Zero);

        Assert.Equal(OrderRejection.NoReachableDeposit, TestOrders.For(match, MatchOrderKind.AssignWorker, [keeper], press).Rejection);
    }

    private static Match NewMatch()
    {
        Match match = TestKeepers.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, []);
        return match;
    }

    private static EntityId SendTo(Match match, EntityId station)
    {
        EntityId keeper = match.SpawnUnit(SideId.Cyan, TestKeepers.Keeper, match.GetBuilding(station).Position + new Vector3(0f, 0f, -3f));
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [keeper], station).Succeeded);
        return keeper;
    }

    private static int HoneyOf(Match match) => TestMatches.GoodsOf(match, SideId.Cyan)[TestKeepers.Honey];
}
