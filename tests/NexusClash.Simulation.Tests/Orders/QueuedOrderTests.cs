using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Orders;

/// <summary>Orders given with Shift go through the same checks, then join each Unit's Order queue.</summary>
public sealed class QueuedOrderTests
{
    private static readonly Vector3 _from = new(-8f, 0f, -8f);
    private static readonly Vector3 _to = new(8f, 0f, 8f);

    [Fact]
    public void AnIdleUnitStartsItsQueuedOrderAndABusyOneQueuesIt()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _from);

        Assert.True(TestOrders.Queue(match, MatchOrderKind.Move, SideId.Cyan, [unit], point: new Vector3(-8f, 0f, 8f)).Succeeded);
        Assert.False(match.IsUnitIdle(unit));
        Assert.Equal(0, match.GetUnit(unit).Queue.Count);

        Assert.True(TestOrders.Queue(match, MatchOrderKind.Move, SideId.Cyan, [unit], point: _to).Succeeded);
        Assert.Equal(1, match.GetUnit(unit).Queue.Count);
    }

    [Fact]
    public void QueuedOrdersAreCheckedLikePlainOnes()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _from);
        EntityId combat = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, _from + new Vector3(2f, 0f, 0f));
        EntityId friend = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, Vector3.Zero);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(8f, 0f, -8f));
        EntityId enemyStation = match.AddBuilding(SideId.Orange, TestMatches.Station, _to);

        Assert.Equal(OrderRejection.NotQueueable, TestOrders.Queue(match, MatchOrderKind.SetAutoRearm, SideId.Cyan, [combat]).Rejection);
        Assert.Equal(OrderRejection.FriendlyTarget, TestOrders.Queue(match, MatchOrderKind.Attack, SideId.Cyan, [combat], friend).Rejection);
        Assert.Equal(OrderRejection.NotOwned, TestOrders.Queue(match, MatchOrderKind.DeliverCargo, SideId.Cyan, [worker], enemyStation).Rejection);
        Assert.Equal(OrderRejection.CannotBuild, TestOrders.Queue(match, MatchOrderKind.Build, SideId.Cyan, [combat], station).Rejection);
        Assert.Equal(OrderRejection.CannotRearm, TestOrders.Queue(match, MatchOrderKind.Rearm, SideId.Cyan, [worker]).Rejection);
    }

    [Theory]
    [InlineData(MatchOrderKind.AssignWorker)]
    [InlineData(MatchOrderKind.DeliverCargo)]
    public void AQueuedOrderForAStationIsRefusedAtAnyOtherBuildingLikeThePlainOne(MatchOrderKind kind)
    {
        Match match = TestMatches.OnFlatGround();
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _from);
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, Vector3.Zero);
        TestOrders.Move(match, SideId.Cyan, [worker], new Vector3(-8f, 0f, 8f));

        Assert.Equal(OrderRejection.NotAStation, TestOrders.Queue(match, kind, SideId.Cyan, [worker], factory).Rejection);
        Assert.Equal(0, match.GetUnit(worker).Queue.Count);
    }

    [Fact]
    public void NothingCanBeQueuedAfterAssignToStation()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _from);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, Vector3.Zero);
        TestOrders.Move(match, SideId.Cyan, [worker], new Vector3(-8f, 0f, 8f));
        Assert.True(TestOrders.Queue(match, MatchOrderKind.AssignWorker, SideId.Cyan, [worker], station).Succeeded);

        Assert.Equal(OrderRejection.AfterLoopingOrder, TestOrders.Queue(match, MatchOrderKind.Move, SideId.Cyan, [worker], point: _to).Rejection);
    }
}
