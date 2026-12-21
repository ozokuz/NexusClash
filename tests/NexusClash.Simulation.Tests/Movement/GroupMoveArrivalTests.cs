using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Movement;

/// <summary>
/// On a generated map, every Robot of a group move gets to its spot and stops: none is left
/// pressing forever against Robots that arrived first, around the HQ or across the map. Past
/// buildings, through gaps between them and in the open, a group loses little time blocked: a Robot
/// counts as blocked on a tick when it covers less than a quarter of its speed along its remaining path.
/// </summary>
public sealed class GroupMoveArrivalTests
{
    private const int SettleSeconds = 30;

    // Measured after #47: at most 0.33 s in all (20 Robots) and one tick for any one Robot, in every one of these moves.
    private const float TotalBlockedSeconds = 0.4f;
    private const float WorstBlockedSeconds = 0.1f;

    /// <summary>How long a group may take through a one-cell gap. Measured: 13.2 s at worst for 20 Robots (before #47, up to ~50 s).</summary>
    private const float GapSeconds = 15f;

    [Fact]
    public void EveryRobotOfAGroupMoveArrivesAndStops()
    {
        Match match = TestMatches.OnGeneratedMap();
        Vector3 cyanHq = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
        Vector3 orangeHq = match.GetBuilding(match.StartingHqOf(SideId.Orange)).Position;

        // Past the HQ, from its west side to its east side.
        List<EntityId> aroundHq = [];
        for (int i = 0; i < 6; i++)
        {
            aroundHq.Add(Spawn(match, cyanHq + new Vector3(-6f, 0f, -1.5f + (i * 0.9f))));
        }

        Assert.True(match.TrySampleNavMesh(cyanHq + new Vector3(7f, 0f, 0f), 4f, out Vector3 pastHq));
        Assert.True(TestOrders.Move(match, SideId.Cyan, [.. aroundHq], pastHq).Succeeded);
        TestMatches.RunTicks(match, SettleSeconds * TickRate.TicksPerSecond);
        AssertAllStopped(match, aroundHq, "around the HQ");

        // A bigger group across the map, the opening Workers included.
        List<EntityId> acrossMap = [.. Observer.Observe(match, Viewer.Of(SideId.Cyan)).Robots.Where(r => r.Side == SideId.Cyan).Select(r => r.Id)];
        for (int i = 0; i < 10; i++)
        {
            acrossMap.Add(Spawn(match, cyanHq + new Vector3(4f + (i % 5 * 1.2f), 0f, 4f + (i / 5 * 1.2f))));
        }

        Assert.True(TestOrders.Move(match, SideId.Cyan, [.. acrossMap], Vector3.Lerp(cyanHq, orangeHq, 0.75f)).Succeeded);
        TestMatches.RunTicks(match, SettleSeconds * 2 * TickRate.TicksPerSecond);
        AssertAllStopped(match, acrossMap, "across the map");
    }

    [Fact]
    public void AGroupFlowsThroughAGapBetweenBuildingsWithoutRobotsStandingStuck()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(0f, 0f, -3.5f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(0f, 0f, 3.5f));
        List<EntityId> group = [];
        for (int i = 0; i < 20; i++)
        {
            group.Add(match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-10f - (i % 4 * 1.2f), 0f, -2f + (i / 4 * 1.2f))));
        }

        Assert.Equal(group.Count, TestOrders.Move(match, [.. group], new Vector3(10f, 0f, 0f)).Accepted);

        AssertHardlyBlocked(match, SecondsStuck(match, group, SettleSeconds));
    }

    [Fact]
    public void AGroupMovingPastAnHqGoesRoundItWideInsteadOfInSingleFile()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestMatches.Hq, Vector3.Zero);

        Dictionary<EntityId, float> blocked = MoveBlock(match, new Vector3(-10f, 0f, -2f), new Vector3(10f, 0f, 0f));
        AssertHardlyBlocked(match, blocked);
    }

    [Fact]
    public void AGroupMovingInTheOpenLosesNoTimeToAvoidance()
    {
        Match match = TestMatches.OnFlatGround();

        Dictionary<EntityId, float> blocked = MoveBlock(match, new Vector3(-10f, 0f, -2f), new Vector3(10f, 0f, 0f));
        AssertHardlyBlocked(match, blocked);
    }

    [Fact]
    public void AGroupFlowsThroughAOneCellGapBetweenFlushBuildings()
    {
        Match match = WithAOneCellGap();

        Dictionary<EntityId, float> blocked = MoveBlock(match, new Vector3(-8f, 0f, -2f), new Vector3(8f, 0f, 0f), robots: 8);
        AssertHardlyBlocked(match, blocked);
    }

    [Theory]
    [InlineData(6, -4f)]
    [InlineData(6, -3f)]
    [InlineData(6, -2f)]
    [InlineData(6, -1f)]
    [InlineData(6, 0f)]
    [InlineData(12, -4f)]
    [InlineData(12, -3f)]
    [InlineData(12, -2f)]
    [InlineData(12, -1f)]
    [InlineData(12, 0f)]
    [InlineData(20, -4f)]
    [InlineData(20, -3f)]
    [InlineData(20, -2f)]
    [InlineData(20, -1f)]
    [InlineData(20, 0f)]
    public void AGroupOfAnySizeGetsThroughAOneCellGapWhereverItStarts(int robots, float startZ)
    {
        Match match = WithAOneCellGap();
        List<EntityId> group = SpawnBlock(match, new Vector3(-8f, 0f, startZ), robots);
        Assert.Equal(group.Count, TestOrders.Move(match, [.. group], new Vector3(8f, 0f, 0f)).Accepted);

        bool arrived = TestMatches.RunUntil(match, () => group.All(id => !match.GetRobot(id).Mover.IsMoving), GapSeconds);

        Assert.True(arrived, $"after {GapSeconds} s, {group.Count(id => match.GetRobot(id).Mover.IsMoving)} of {robots} Robots were still on the way");
        Assert.All(group, id => Assert.True(match.GetRobot(id).Position.X > 2f, $"Robot {id.Value} stopped at {match.GetRobot(id).Position}, short of the gap's far end"));
    }

    [Fact]
    public void AGroupMovesAlongAWallOfThreeFlushBuildings()
    {
        Match match = TestMatches.OnFlatGround();
        foreach (float x in (float[])[-4f, 0f, 4f])
        {
            match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(x, 0f, 0f));
        }

        Dictionary<EntityId, float> blocked = MoveBlock(match, new Vector3(-10f, 0f, 2.6f), new Vector3(10f, 0f, 4f));
        AssertHardlyBlocked(match, blocked);
    }

    /// <summary>Flat ground with two HQs 1 m apart and a wall of two more HQs either side, so the one-cell gap from z = 0 to 1 is the way through.</summary>
    private static Match WithAOneCellGap()
    {
        Match match = TestMatches.OnFlatGround();
        foreach (float z in (float[])[-10.5f, -6.5f, -2.5f, 2.5f, 6.5f, 10.5f])
        {
            match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(0f, 0f, z));
        }

        return match;
    }

    /// <summary>
    /// Spawns Combat robots in a block four deep from <paramref name="front"/> (the block's front-left
    /// Robot; rows 1.2 m apart further along z, ranks 1.2 m apart back along -x).
    /// </summary>
    private static List<EntityId> SpawnBlock(Match match, Vector3 front, int robots)
    {
        List<EntityId> group = [];
        for (int i = 0; i < robots; i++)
        {
            group.Add(match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, front + new Vector3(-(i % 4 * 1.2f), 0f, i / 4 * 1.2f)));
        }

        return group;
    }

    /// <summary>Moves a block (<see cref="SpawnBlock"/>) to <paramref name="goal"/> and returns how long each Robot was blocked on the way.</summary>
    private static Dictionary<EntityId, float> MoveBlock(Match match, Vector3 front, Vector3 goal, int robots = 20)
    {
        List<EntityId> group = SpawnBlock(match, front, robots);
        Assert.Equal(group.Count, TestOrders.Move(match, [.. group], goal).Accepted);
        return SecondsStuck(match, group, SettleSeconds);
    }

    /// <summary>Every Robot arrived, with next to no time blocked for the group or any one Robot.</summary>
    private static void AssertHardlyBlocked(Match match, Dictionary<EntityId, float> blocked)
    {
        string measured = $"{blocked.Values.Sum():0.00} s blocked in all, worst Robot {blocked.Values.Max():0.00} s";
        Assert.All(blocked.Keys, id => Assert.False(match.GetRobot(id).Mover.IsMoving, $"Robot {id.Value} never arrived ({measured})"));
        Assert.True(blocked.Values.Sum() < TotalBlockedSeconds, measured);
        Assert.True(blocked.Values.Max() < WorstBlockedSeconds, measured);
    }

    /// <summary>
    /// Runs until every Robot of <paramref name="group"/> has stopped, or <paramref name="maxSeconds"/>,
    /// and returns how long each spent stuck: moving, yet covering under a quarter of its speed along
    /// what is left of its path.
    /// </summary>
    private static Dictionary<EntityId, float> SecondsStuck(Match match, List<EntityId> group, int maxSeconds)
    {
        var stuckTicks = group.ToDictionary(id => id, _ => 0);
        var left = group.ToDictionary(id => id, id => PathLeft(match.GetRobot(id)));
        for (int tick = 0; tick < maxSeconds * TickRate.TicksPerSecond && group.Any(id => match.GetRobot(id).Mover.IsMoving); tick++)
        {
            TestMatches.RunTicks(match, 1);
            foreach (EntityId id in group)
            {
                RobotState robot = match.GetRobot(id);
                if (!robot.Mover.IsMoving)
                {
                    continue;
                }

                float now = PathLeft(robot);
                if (left[id] - now < robot.Speed * 0.25f / TickRate.TicksPerSecond)
                {
                    stuckTicks[id]++;
                }

                left[id] = now;
            }
        }

        return stuckTicks.ToDictionary(pair => pair.Key, pair => pair.Value / (float)TickRate.TicksPerSecond);
    }

    private static float PathLeft(RobotState robot)
    {
        Vector3 at = robot.Position;
        float length = 0f;
        foreach (Vector3 waypoint in robot.Mover.RemainingPath)
        {
            length += FlatDistance(at, waypoint);
            at = waypoint;
        }

        return length + FlatDistance(at, robot.Mover.Destination);
    }

    private static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    private static EntityId Spawn(Match match, Vector3 near)
    {
        Assert.True(match.TrySampleNavMesh(near, 4f, out Vector3 at));
        return match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, at);
    }

    private static void AssertAllStopped(Match match, List<EntityId> group, string move)
    {
        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        foreach (EntityId id in group)
        {
            Assert.True(view.TryGetRobot(id, out RobotView robot));
            Assert.False(robot.IsMoving, $"Robot {id.Value} is still moving {move}, at {robot.Position}");
        }
    }
}
