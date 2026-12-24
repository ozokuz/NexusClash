using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Orders;

/// <summary>
/// The debug menu's tools (spawn a Robot, destroy a Robot or building, explore the Map, add Goods) are orders like any other: the
/// match applies them on a tick boundary and a Replay records them, so a Solo match that used them
/// plays back in sync.
/// </summary>
public sealed class DebugOrderTests
{
    private const int Seed = 4242;

    [Fact]
    public void ADebugSpawnPutsTheRobotBesideTheIssuersBuilding()
    {
        Match match = BotMatches.CreateMatch(Seed);
        EntityId hq = match.StartingHqOf(SideId.Orange);

        OrderOutcome outcome = TestMatches.Order(match, SideId.Orange, MatchOrder.DebugSpawnRobot(SideId.Orange, hq, TestMatches.CombatRobot));

        Assert.Equal(OrderRejection.None, outcome.Rejection);
        Assert.True(match.TryGetRobot(outcome.Created, out RobotState robot));
        Assert.Equal(SideId.Orange, robot.Side);
        Assert.Equal(TestMatches.CombatRobot, robot.Definition);
    }

    [Fact]
    public void ADebugSpawnAtAnotherSidesBuildingIsRefused()
    {
        Match match = BotMatches.CreateMatch(Seed);

        OrderOutcome outcome = TestMatches.Order(
            match, SideId.Cyan, MatchOrder.DebugSpawnRobot(SideId.Cyan, match.StartingHqOf(SideId.Orange), TestMatches.Worker));

        Assert.NotEqual(OrderRejection.None, outcome.Rejection);
        Assert.True(outcome.Created.IsNone);
    }

    [Fact]
    public void ADebugExploreLeavesNoCellOfTheIssuersTeamUnexplored()
    {
        Match match = BotMatches.CreateMatch(Seed);

        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugExploreMap(SideId.Cyan)).Rejection);

        Assert.DoesNotContain(VisibilityState.Unexplored, match.Fog.TeamOf(SideId.Cyan).Cells);
        Assert.Contains(VisibilityState.Unexplored, match.Fog.TeamOf(SideId.Orange).Cells);
    }

    [Fact]
    public void DebugGoodsAddThatMuchOfEveryGood()
    {
        Match match = BotMatches.CreateMatch(Seed);
        GoodAmounts before = TestMatches.GoodsOf(match, SideId.Cyan);

        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugAddGoods(SideId.Cyan, 50)).Rejection);

        GoodAmounts after = TestMatches.GoodsOf(match, SideId.Cyan);
        Assert.Equal(ShippedGoods.Of(before.Wood + 50, before.Ore + 50, before.Crystal + 50, before.Metal + 50, before.Ammo + 50), after);
    }

    [Fact]
    public void ADebugDestroyDestroysTheIssuersOwnRobotThroughTheTicksRemovals()
    {
        Match match = BotMatches.CreateMatch(Seed);
        EntityId robot = FirstRobotOf(match, SideId.Cyan);

        match.Submit(SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, robot));
        TickResult result = ScenarioKeyframes.Step(match);

        Assert.Equal(OrderRejection.None, result.Outcomes[0].Rejection);
        Assert.False(match.TryGetRobot(robot, out _));
        Assert.Contains(result.Events, tickEvent => tickEvent is EntityDestroyed destroyed && destroyed.Entity == robot);
    }

    [Fact]
    public void ADebugDestroyDestroysTheIssuersOwnBuildingAndItsLastHqsLossEndsTheMatch()
    {
        Match match = BotMatches.CreateMatch(Seed);
        EntityId hq = match.StartingHqOf(SideId.Orange);

        match.Submit(SideId.Orange, MatchOrder.DebugDestroy(SideId.Orange, hq));
        TickResult result = ScenarioKeyframes.Step(match);

        Assert.Equal(OrderRejection.None, result.Outcomes[0].Rejection);
        Assert.False(match.TryGetBuilding(hq, out _));
        Assert.False(match.Pathfinder.Footprints.ContainsKey(hq));
        Assert.Contains(result.Events, tickEvent => tickEvent is EntityDestroyed destroyed && destroyed.Entity == hq);
        Assert.True(match.Outcome.IsOver);
        Assert.Equal(MatchEndReason.HqDestroyed, match.Outcome.EndReason);
        Assert.Equal(MatchFormats.TeamOf(MatchFormat.OneVsOne, SideId.Cyan), match.Outcome.WinningTeam);
    }

    [Fact]
    public void ADebugDestroyOfAnyIdButTheIssuersOwnLiveRobotOrBuildingIsRefusedAlike()
    {
        Match match = BotMatches.CreateMatch(Seed);
        EntityId enemy = FirstRobotOf(match, SideId.Orange);
        EntityId enemyHq = match.StartingHqOf(SideId.Orange);

        OrderRejection onNothing = TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, new EntityId(9_999))).Rejection;

        Assert.NotEqual(OrderRejection.None, onNothing);
        Assert.Equal(onNothing, TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, enemy)).Rejection);
        Assert.Equal(onNothing, TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, enemyHq)).Rejection);
        Assert.True(match.TryGetRobot(enemy, out _));
        Assert.True(match.TryGetBuilding(enemyHq, out _));
    }

    [Fact]
    public void NoOrderAppliesOnceTheMatchHasEnded()
    {
        Match match = BotMatches.CreateMatch(Seed);
        TestMatches.Order(match, SideId.Orange, MatchOrder.DebugDestroy(SideId.Orange, match.StartingHqOf(SideId.Orange)));
        Assert.True(match.Outcome.IsOver);
        EntityId robot = FirstRobotOf(match, SideId.Cyan);

        Assert.Equal(OrderRejection.MatchEnded, TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugAddGoods(SideId.Cyan, 50)).Rejection);
        Assert.Equal(OrderRejection.MatchEnded, TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, robot)).Rejection);
        Assert.True(match.TryGetRobot(robot, out _));
    }

    [Fact]
    public void AMatchThatUsedTheDebugToolsReplaysInSync()
    {
        MatchRunner runner = BotMatches.Create(Seed);
        runner.Run(TickRate.TicksPerSecond);
        runner.Match.Submit(SideId.Cyan, MatchOrder.DebugExploreMap(SideId.Cyan));
        runner.Match.Submit(SideId.Cyan, MatchOrder.DebugAddGoods(SideId.Cyan, 50));
        runner.Match.Submit(SideId.Cyan, MatchOrder.DebugSpawnRobot(SideId.Cyan, runner.Match.StartingHqOf(SideId.Cyan), TestMatches.CombatRobot));
        runner.Match.Submit(SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, FirstRobotOf(runner.Match, SideId.Cyan)));
        runner.Run(5 * TickRate.TicksPerSecond);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder!.Finish(Header(runner.Match.Tick))));

        ReplayPlayback playback = new(replay, BotMatches.CreateMatch(Seed));
        playback.PlayToEnd();

        Assert.Equal(4, CountDebugOrders(replay));
        Assert.False(playback.IsOutOfSync);
        Assert.Equal(runner.Match.ComputeStateHash(), playback.Match.ComputeStateHash());
        Assert.Equal(
            Observer.Observe(runner.Match, Viewer.Of(SideId.Cyan)).Robots.Count,
            Observer.Observe(playback.Match, Viewer.Of(SideId.Cyan)).Robots.Count);
    }

    private static int CountDebugOrders(Replay replay)
    {
        int count = 0;
        foreach (AppliedOrder applied in replay.Orders)
        {
            if (applied.Order.Kind.IsDebug())
            {
                count++;
            }
        }

        return count;
    }

    private static EntityId FirstRobotOf(Match match, SideId side)
    {
        foreach (RobotState robot in match.Robots)
        {
            if (robot.Side == side)
            {
                return robot.Id;
            }
        }

        throw new System.InvalidOperationException($"{side} has no Robot.");
    }

    private static ReplayHeader Header(long lengthTicks) =>
        new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], lengthTicks, false, null, MatchEndReason.None);
}
