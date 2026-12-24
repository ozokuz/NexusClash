using System.Linq;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Production;

/// <summary>A Robot Factory's queue: one build at a time, charged at its start, spawned on reachable ground next to the factory.</summary>
public sealed class RobotFactoryTests
{
    private static readonly Vector3 _factoryAt = new(6f, 0f, 6f);

    private static (Match Match, EntityId Factory) MatchWithFactory(GoodAmounts goods)
    {
        Match match = TestMatches.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, goods);
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, _factoryAt);
        return (match, factory);
    }

    private static RobotFactoryState QueueOf(Match match, EntityId factory) => match.GetBuilding(factory).RobotFactory!;

    /// <summary>Gives Cyan's EnqueueRobot orders for <paramref name="robots"/> at <paramref name="factory"/>, in that order, and runs the one tick they apply in.</summary>
    private static void Enqueue(Match match, EntityId factory, params DefinitionId[] robots)
    {
        foreach (DefinitionId robot in robots)
        {
            match.Submit(SideId.Cyan, MatchOrder.EnqueueRobot(SideId.Cyan, factory, robot));
        }

        TickResult tick = ScenarioKeyframes.Step(match);
        Assert.All(tick.Outcomes, outcome => Assert.True(outcome.Succeeded, $"The EnqueueRobot order was refused: {outcome.Rejection}."));
    }

    /// <summary>The cap slots Cyan's running builds hold: its Robot count less the Robots it has.</summary>
    private static int ReservedSlots(Match match) =>
        match.RobotCountOf(SideId.Cyan) - match.Robots.Count(robot => robot.Side == SideId.Cyan && robot.IsAlive);

    private static OrderOutcome Pause(Match match, EntityId factory, bool paused) =>
        TestOrders.OnBuilding(match, MatchOrderKind.PauseRobotFactory, factory, paused ? 1 : 0);

    [Fact]
    public void TheFirstEntryStartsAtOnceAndIsChargedOnce()
    {
        (Match match, EntityId factory) = MatchWithFactory(ShippedGoods.Of(100, 0));

        Enqueue(match, factory, TestMatches.Worker, TestMatches.Worker);

        RobotFactoryState queue = QueueOf(match, factory);
        Assert.True(queue.HasActiveBuild);
        Assert.Equal(TestMatches.Worker, queue.ActiveRobot);
        Assert.Single(queue.Waiting);
        Assert.Equal(70, TestMatches.GoodsOf(match, SideId.Cyan).Wood);
        Assert.Equal(1, ReservedSlots(match));

        TestMatches.RunTicks(match, 30);
        Assert.Equal(70, TestMatches.GoodsOf(match, SideId.Cyan).Wood);
    }

    [Fact]
    public void ACompletedBuildSpawnsItsRobotOnReachableGroundNextToTheFactory()
    {
        (Match match, EntityId factory) = MatchWithFactory(ShippedGoods.Of(100, 0));
        List<RobotProduced> produced = new();

        Enqueue(match, factory, TestMatches.Worker);
        for (int i = 0; i < 3 * TickRate.TicksPerSecond && produced.Count == 0; i++)
        {
            produced.AddRange(match.Step().Events.OfType<RobotProduced>());
        }

        RobotProduced made = Assert.Single(produced);
        Assert.Equal(factory, made.Factory);
        Assert.Equal(SideId.Cyan, made.Side);
        RobotState robot = match.GetRobot(made.Robot);
        Assert.Equal(SideId.Cyan, robot.Side);
        Assert.NotNull(robot.Gathering);
        Vector3 offset = robot.Position - _factoryAt;
        Assert.True(System.MathF.Abs(offset.X) >= 2f || System.MathF.Abs(offset.Z) >= 2f, "The Robot stands outside the footprint.");
        Assert.InRange(new Vector2(offset.X, offset.Z).Length(), 2f, 7f);
        Assert.True(match.Pathfinder.FindPath(robot.Position, Vector3.Zero).IsComplete);
        Assert.Equal(0, ReservedSlots(match));
        Assert.False(QueueOf(match, factory).HasActiveBuild);
    }

    [Fact]
    public void TheBuildTakesItsBuildTime()
    {
        (Match match, EntityId factory) = MatchWithFactory(ShippedGoods.Of(100, 0));
        Enqueue(match, factory, TestMatches.Worker);

        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond - 3);
        Assert.Empty(match.Robots);
        TestMatches.RunTicks(match, 3);
        Assert.Single(match.Robots);
    }

    [Fact]
    public void RemovingAWaitingEntryTakesItOffTheQueueWithoutCharging()
    {
        (Match match, EntityId factory) = MatchWithFactory(ShippedGoods.Of(100, 100, 0, 20));
        Enqueue(match, factory, TestMatches.Worker, TestMatches.CombatRobot, TestMatches.Worker);

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.CancelWaitingRobot, factory, 0).Succeeded);
        Assert.Equal(OrderRejection.InvalidWaitingIndex, TestOrders.OnBuilding(match, MatchOrderKind.CancelWaitingRobot, factory, 5).Rejection);

        RobotFactoryState queue = QueueOf(match, factory);
        Assert.Equal([TestMatches.Worker], queue.Waiting);
        Assert.Equal(ShippedGoods.Of(70, 100, 0, 20), TestMatches.GoodsOf(match, SideId.Cyan));
    }

    [Fact]
    public void APausedFactoryHoldsItsBuildAndStartsNothing()
    {
        (Match match, EntityId factory) = MatchWithFactory(ShippedGoods.Of(100, 0));
        Enqueue(match, factory, TestMatches.Worker);
        TestMatches.RunTicks(match, 10);
        float elapsed = QueueOf(match, factory).Elapsed;

        Assert.True(Pause(match, factory, true).Succeeded);
        Assert.Equal(OrderRejection.AlreadySet, Pause(match, factory, true).Rejection);
        TestMatches.RunTicks(match, 120);
        Assert.Equal(elapsed, QueueOf(match, factory).Elapsed);
        Assert.Empty(match.Robots);

        Pause(match, factory, false);
        Assert.True(TestMatches.RunUntil(match, () => match.Robots.Count == 1, 3f));
    }

    [Fact]
    public void AnEntryQueuedWhilePausedIsChargedOnlyWhenTheFactoryResumes()
    {
        (Match match, EntityId factory) = MatchWithFactory(ShippedGoods.Of(100, 0));
        Pause(match, factory, true);

        Enqueue(match, factory, TestMatches.Worker);
        TestMatches.RunTicks(match, 5);
        Assert.False(QueueOf(match, factory).HasActiveBuild);
        Assert.Equal(100, TestMatches.GoodsOf(match, SideId.Cyan).Wood);

        Pause(match, factory, false);
        Assert.True(QueueOf(match, factory).HasActiveBuild);
        Assert.Empty(QueueOf(match, factory).Waiting);
        Assert.Equal(70, TestMatches.GoodsOf(match, SideId.Cyan).Wood);
    }

    [Fact]
    public void MissingGoodsBlockTheNextEntryUntilTheyAreDeposited()
    {
        (Match match, EntityId factory) = MatchWithFactory(ShippedGoods.Of(10, 0));
        Enqueue(match, factory, TestMatches.Worker);

        RobotFactoryState queue = QueueOf(match, factory);
        Assert.False(queue.HasActiveBuild);
        Assert.Equal(ProductionBlock.MissingGoods, queue.Block);
        Assert.Equal(ShippedGoods.Of(20, 0), queue.Missing);

        TestMatches.RunTicks(match, 30);
        Assert.False(queue.HasActiveBuild);

        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Wood, 20);
        TestMatches.RunTicks(match, 1);
        Assert.True(queue.HasActiveBuild);
        Assert.Equal(ProductionBlock.None, queue.Block);
        Assert.Equal(0, TestMatches.GoodsOf(match, SideId.Cyan).Wood);
    }

    [Fact]
    public void TheRobotCapBlocksUntilARobotDies()
    {
        (Match match, EntityId factory) = MatchWithFactory(ShippedGoods.Of(100, 0));
        List<EntityId> robots = new();
        for (int i = 0; i < TestMatches.MaxRobotsPerSide; i++)
        {
            robots.Add(match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-10f + i * 2f, 0f, -10f)));
        }

        Enqueue(match, factory, TestMatches.Worker);
        RobotFactoryState queue = QueueOf(match, factory);
        Assert.Equal(ProductionBlock.RobotCap, queue.Block);
        Assert.Equal(100, TestMatches.GoodsOf(match, SideId.Cyan).Wood);

        TestDamage.Destroy(match, robots[0]);
        TestMatches.RunTicks(match, 1);
        Assert.True(queue.HasActiveBuild);
        Assert.Equal(TestMatches.MaxRobotsPerSide, match.RobotCountOf(SideId.Cyan));
    }

    [Fact]
    public void ARunningBuildHoldsACapSlot()
    {
        (Match match, EntityId factory) = MatchWithFactory(ShippedGoods.Of(300, 0));
        EntityId second = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, new Vector3(-6f, 0f, -6f));
        for (int i = 0; i < TestMatches.MaxRobotsPerSide - 1; i++)
        {
            match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-10f + i * 2f, 0f, 10f));
        }

        Enqueue(match, factory, TestMatches.Worker);
        Enqueue(match, second, TestMatches.Worker);

        Assert.True(QueueOf(match, factory).HasActiveBuild);
        Assert.Equal(ProductionBlock.RobotCap, QueueOf(match, second).Block);
    }

    [Fact]
    public void ADestroyedFactoryGivesItsCapSlotBackWithoutARefund()
    {
        (Match match, EntityId factory) = MatchWithFactory(ShippedGoods.Of(100, 0));
        Enqueue(match, factory, TestMatches.Worker, TestMatches.Worker);

        TestDamage.Destroy(match, factory);

        Assert.Equal(0, ReservedSlots(match));
        Assert.Equal(70, TestMatches.GoodsOf(match, SideId.Cyan).Wood);
        Assert.False(TestOrders.Enqueue(match, SideId.Cyan, factory, TestMatches.Worker).Applied);
    }

    [Fact]
    public void AConstructionSiteTakesNoRobotsUntilItIsFinished()
    {
        Match match = TestMatches.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(100, 0));
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, _factoryAt, underConstruction: true);

        Assert.Equal(OrderRejection.NotOperational, TestOrders.Enqueue(match, SideId.Cyan, site, TestMatches.Worker).Rejection);
        Assert.Empty(QueueOf(match, site).Waiting);

        match.FinishConstruction(site);
        Enqueue(match, site, TestMatches.Worker);
        Assert.True(QueueOf(match, site).HasActiveBuild);
    }

    [Fact]
    public void AKeyframeMidBuildRestoresTheQueueAndTheCapSlot()
    {
        (Match match, EntityId factory) = MatchWithFactory(ShippedGoods.Of(100, 0));
        Enqueue(match, factory, TestMatches.Worker, TestMatches.Worker);
        TestMatches.RunTicks(match, 19);
        SimulationKeyframe keyframe = match.CaptureKeyframe();

        TestMatches.RunTicks(match, 200);
        Assert.NotEqual(keyframe.StateHash, match.ComputeStateHash());

        match.RestoreKeyframe(keyframe);
        Assert.Equal(keyframe.StateHash, match.ComputeStateHash());
        RobotFactoryState queue = QueueOf(match, factory);
        Assert.True(queue.HasActiveBuild);
        Assert.Single(queue.Waiting);
        Assert.Equal(1, ReservedSlots(match));
        Assert.Empty(match.Robots);
    }

    [Fact]
    public void AFullQueueRefusesAnotherRobot()
    {
        (Match match, EntityId factory) = MatchWithFactory(ShippedGoods.Of(100, 0));
        Assert.True(TestOrders.Enqueue(match, SideId.Cyan, factory, TestMatches.Worker).Succeeded);
        for (int i = 0; i < TestMatches.MaxWaitingRobots; i++)
        {
            Assert.True(TestOrders.Enqueue(match, SideId.Cyan, factory, TestMatches.Worker).Succeeded);
        }

        OrderOutcome refused = TestOrders.Enqueue(match, SideId.Cyan, factory, TestMatches.Worker);

        Assert.False(refused.Applied);
        Assert.Equal(OrderRejection.QueueFull, refused.Rejection);
        Assert.Equal(TestMatches.MaxWaitingRobots, QueueOf(match, factory).Waiting.Count);
    }
}
