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
/// The debug menu's tools (spawn a Robot, explore the Map, add Goods) are orders like any other: the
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
        Assert.Equal(new GoodAmounts(before.Wood + 50, before.Ore + 50, before.Crystal + 50, before.Metal + 50, before.Ammo + 50), after);
    }

    [Fact]
    public void AMatchThatUsedTheDebugToolsReplaysInSync()
    {
        MatchRunner runner = BotMatches.Create(Seed);
        runner.Run(TickRate.TicksPerSecond);
        runner.Match.Submit(SideId.Cyan, MatchOrder.DebugExploreMap(SideId.Cyan));
        runner.Match.Submit(SideId.Cyan, MatchOrder.DebugAddGoods(SideId.Cyan, 50));
        runner.Match.Submit(SideId.Cyan, MatchOrder.DebugSpawnRobot(SideId.Cyan, runner.Match.StartingHqOf(SideId.Cyan), TestMatches.CombatRobot));
        runner.Run(5 * TickRate.TicksPerSecond);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder!.Finish(Header(runner.Match.Tick))));

        ReplayPlayback playback = new(replay, BotMatches.CreateMatch(Seed));
        playback.PlayToEnd();

        Assert.Equal(3, CountDebugOrders(replay));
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
            if (applied.Order.Kind is MatchOrderKind.DebugSpawnRobot or MatchOrderKind.DebugExploreMap or MatchOrderKind.DebugAddGoods)
            {
                count++;
            }
        }

        return count;
    }

    private static ReplayHeader Header(long lengthTicks) =>
        new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], lengthTicks, false, null, MatchEndReason.None);
}
