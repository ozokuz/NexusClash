using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Orders;

/// <summary>Orders given with Shift go through the same checks, then join each Robot's Order queue.</summary>
public sealed class QueuedOrderTests
{
    private static readonly Vector3 _from = new(-8f, 0f, -8f);
    private static readonly Vector3 _to = new(8f, 0f, 8f);

    [Fact]
    public void AnIdleRobotStartsItsQueuedOrderAndABusyOneQueuesIt()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _from);

        Assert.True(OrderTestMatches.Queue(match, MatchOrderKind.Move, SideId.Cyan, [robot], point: new Vector3(-8f, 0f, 8f)).Succeeded);
        Assert.False(match.IsRobotIdle(robot));
        Assert.Equal(0, match.GetRobot(robot).Queue.Count);

        Assert.True(OrderTestMatches.Queue(match, MatchOrderKind.Move, SideId.Cyan, [robot], point: _to).Succeeded);
        Assert.Equal(1, match.GetRobot(robot).Queue.Count);
    }

    [Fact]
    public void QueuedOrdersAreCheckedLikePlainOnes()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _from);
        EntityId combat = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _from + new Vector3(2f, 0f, 0f));
        EntityId friend = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, Vector3.Zero);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(8f, 0f, -8f));
        EntityId enemyStation = match.AddBuilding(SideId.Orange, TestMatches.Station, _to);

        Assert.Equal(OrderRejection.NotQueueable, OrderTestMatches.Queue(match, MatchOrderKind.SetAutoRearm, SideId.Cyan, [combat]).Rejection);
        Assert.Equal(OrderRejection.FriendlyTarget, OrderTestMatches.Queue(match, MatchOrderKind.Attack, SideId.Cyan, [combat], friend).Rejection);
        Assert.Equal(OrderRejection.NotOwned, OrderTestMatches.Queue(match, MatchOrderKind.DeliverCargo, SideId.Cyan, [worker], enemyStation).Rejection);
        Assert.Equal(OrderRejection.NotAWorker, OrderTestMatches.Queue(match, MatchOrderKind.Build, SideId.Cyan, [combat], station).Rejection);
        Assert.Equal(OrderRejection.NotACombatRobot, OrderTestMatches.Queue(match, MatchOrderKind.Rearm, SideId.Cyan, [worker]).Rejection);
    }

    [Fact]
    public void NothingCanBeQueuedAfterAssignToStation()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _from);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, Vector3.Zero);
        OrderTestMatches.Move(match, SideId.Cyan, [worker], new Vector3(-8f, 0f, 8f));
        Assert.True(OrderTestMatches.Queue(match, MatchOrderKind.AssignWorker, SideId.Cyan, [worker], station).Succeeded);

        Assert.Equal(OrderRejection.AfterLoopingOrder, OrderTestMatches.Queue(match, MatchOrderKind.Move, SideId.Cyan, [worker], point: _to).Rejection);
    }
}
