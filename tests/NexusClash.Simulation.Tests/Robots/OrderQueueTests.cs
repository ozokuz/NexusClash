using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Robots;

/// <summary>A Robot works through its Order queue once its current Order is done; a plain Order replaces the queue.</summary>
public sealed class OrderQueueTests
{
    [Fact]
    public void QueuedMovesRunOneAfterAnother()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-8f, 0f, -8f));
        TestOrders.Move(match, [robot], new Vector3(-8f, 0f, 8f));

        Assert.True(TestOrders.Queue(match, MatchOrderKind.Move, [robot], point: new Vector3(8f, 0f, 8f)).Succeeded);
        Assert.True(TestOrders.Queue(match, MatchOrderKind.Move, [robot], point: new Vector3(8f, 0f, -8f)).Succeeded);
        Assert.Equal(2, match.GetRobot(robot).Queue.Count);

        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(robot).Queue.Count == 1, 15f));
        Assert.True(match.GetRobot(robot).Position.Z > 7f);
        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(robot).Queue.Count == 0, 15f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsRobotIdle(robot), 15f));
        Vector3 at = match.GetRobot(robot).Position;
        Assert.True(Vector2.Distance(new Vector2(at.X, at.Z), new Vector2(8f, -8f)) < 0.6f, $"stopped at {at}");
    }

    [Fact]
    public void APlainMoveClearsTheQueue()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-8f, 0f, -8f));
        TestOrders.Move(match, [robot], new Vector3(-8f, 0f, 8f));
        TestOrders.Queue(match, MatchOrderKind.Move, [robot], point: new Vector3(8f, 0f, 8f));
        Assert.Equal(1, match.GetRobot(robot).Queue.Count);

        TestOrders.Move(match, [robot], new Vector3(0f, 0f, 0f));

        Assert.Equal(0, match.GetRobot(robot).Queue.Count);
    }

    [Fact]
    public void NothingCanFollowAssignToStationAndRobotsTakeOnlyTheirOrders()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, Vector3.Zero);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-8f, 0f, -8f));
        EntityId combat = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(8f, 0f, -8f));
        EntityId idleWorker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(8f, 0f, 8f));
        TestOrders.Move(match, [worker], new Vector3(-8f, 0f, 8f));

        Assert.True(TestOrders.Queue(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        Assert.Equal(OrderRejection.AfterLoopingOrder, TestOrders.Queue(match, MatchOrderKind.Move, [worker]).Rejection);
        Assert.Equal(OrderRejection.NotAWorker, TestOrders.Queue(match, MatchOrderKind.Build, [combat], station).Rejection);
        Assert.Equal(OrderRejection.NotACombatRobot, TestOrders.Queue(match, MatchOrderKind.Rearm, [idleWorker]).Rejection);
    }

    [Fact]
    public void AQueuedOrderWhoseTargetIsGoneIsSkipped()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(6f, 0f, 6f), underConstruction: true);
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-8f, 0f, -8f));
        TestOrders.Move(match, [robot], new Vector3(-8f, 0f, -4f));
        TestOrders.Queue(match, MatchOrderKind.Build, [robot], site);
        TestOrders.Queue(match, MatchOrderKind.Move, [robot], point: new Vector3(-4f, 0f, -4f));
        Assert.Equal(2, match.GetRobot(robot).Queue.Count);

        TestDamage.Destroy(match, site);

        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(robot).Queue.Count == 0, 10f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsRobotIdle(robot), 10f));
        Assert.True(match.GetRobot(robot).Position.X > -5f);
    }
}
