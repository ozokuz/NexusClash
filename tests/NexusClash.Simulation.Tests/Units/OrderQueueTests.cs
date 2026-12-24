using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Units;

/// <summary>A Unit works through its Order queue once its current Order is done; a plain Order replaces the queue.</summary>
public sealed class OrderQueueTests
{
    [Fact]
    public void QueuedMovesRunOneAfterAnother()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-8f, 0f, -8f));
        TestOrders.Move(match, [unit], new Vector3(-8f, 0f, 8f));

        Assert.True(TestOrders.Queue(match, MatchOrderKind.Move, [unit], point: new Vector3(8f, 0f, 8f)).Succeeded);
        Assert.True(TestOrders.Queue(match, MatchOrderKind.Move, [unit], point: new Vector3(8f, 0f, -8f)).Succeeded);
        Assert.Equal(2, match.GetUnit(unit).Queue.Count);

        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(unit).Queue.Count == 1, 15f));
        Assert.True(match.GetUnit(unit).Position.Z > 7f);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(unit).Queue.Count == 0, 15f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(unit), 15f));
        Vector3 at = match.GetUnit(unit).Position;
        Assert.True(Vector2.Distance(new Vector2(at.X, at.Z), new Vector2(8f, -8f)) < 0.6f, $"stopped at {at}");
    }

    [Fact]
    public void APlainMoveClearsTheQueue()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-8f, 0f, -8f));
        TestOrders.Move(match, [unit], new Vector3(-8f, 0f, 8f));
        TestOrders.Queue(match, MatchOrderKind.Move, [unit], point: new Vector3(8f, 0f, 8f));
        Assert.Equal(1, match.GetUnit(unit).Queue.Count);

        TestOrders.Move(match, [unit], new Vector3(0f, 0f, 0f));

        Assert.Equal(0, match.GetUnit(unit).Queue.Count);
    }

    [Fact]
    public void NothingCanFollowAssignToStationAndUnitsTakeOnlyTheirOrders()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, Vector3.Zero);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-8f, 0f, -8f));
        EntityId combat = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(8f, 0f, -8f));
        EntityId idleWorker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(8f, 0f, 8f));
        TestOrders.Move(match, [worker], new Vector3(-8f, 0f, 8f));

        Assert.True(TestOrders.Queue(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        Assert.Equal(OrderRejection.AfterLoopingOrder, TestOrders.Queue(match, MatchOrderKind.Move, [worker]).Rejection);
        Assert.Equal(OrderRejection.CannotBuild, TestOrders.Queue(match, MatchOrderKind.Build, [combat], station).Rejection);
        Assert.Equal(OrderRejection.CannotRearm, TestOrders.Queue(match, MatchOrderKind.Rearm, [idleWorker]).Rejection);
    }

    [Fact]
    public void AQueuedOrderWhoseTargetIsGoneIsSkipped()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(6f, 0f, 6f), underConstruction: true);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-8f, 0f, -8f));
        TestOrders.Move(match, [unit], new Vector3(-8f, 0f, -4f));
        TestOrders.Queue(match, MatchOrderKind.Build, [unit], site);
        TestOrders.Queue(match, MatchOrderKind.Move, [unit], point: new Vector3(-4f, 0f, -4f));
        Assert.Equal(2, match.GetUnit(unit).Queue.Count);

        TestDamage.Destroy(match, site);

        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(unit).Queue.Count == 0, 10f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(unit), 10f));
        Assert.True(match.GetUnit(unit).Position.X > -5f);
    }
}
