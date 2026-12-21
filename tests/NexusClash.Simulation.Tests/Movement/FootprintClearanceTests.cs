using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Movement;

/// <summary>
/// No part of a Robot's body enters a building's footprint, whether the Robot is moving past it or
/// standing by it when others shove it aside (ADR 0016).
/// </summary>
public sealed class FootprintClearanceTests
{
    private const int MaxSeconds = 30;

    /// <summary>What rounding in positions and ORCA's half-planes may cost, in metres.</summary>
    private const float RoundingError = 0.001f;

    [Fact]
    public void RobotsMovingThroughAOneCellGapKeepTheirBodiesOutOfTheFootprints()
    {
        Match match = TestMatches.OnFlatGround();
        foreach (float z in (float[])[-10.5f, -6.5f, -2.5f, 2.5f, 6.5f, 10.5f])
        {
            match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(0f, 0f, z));
        }

        List<EntityId> group = SpawnBlock(match, new Vector3(-8f, 0f, -2f), 20);
        Assert.Equal(group.Count, TestOrders.Move(match, [.. group], new Vector3(8f, 0f, 0f)).Accepted);

        AssertStaysOutOfFootprints(match);
    }

    [Fact]
    public void RobotsMovingRoundABuildingKeepTheirBodiesOutOfItsFootprint()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestMatches.Hq, Vector3.Zero);
        List<EntityId> group = SpawnBlock(match, new Vector3(-6f, 0f, -2f), 20);
        Assert.Equal(group.Count, TestOrders.Move(match, [.. group], new Vector3(6f, 0f, 0f)).Accepted);

        AssertStaysOutOfFootprints(match);
    }

    [Fact]
    public void StandingRobotsShovedAgainstABuildingKeepTheirBodiesOutOfItsFootprint()
    {
        // A row stands along the HQ's west face, touching it; a group walks along the row and through it.
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestMatches.Hq, Vector3.Zero);
        float radius = match.Definitions.GetRobot(TestMatches.CombatRobot).Radius;
        List<EntityId> standing = [];
        for (int i = 0; i < 4; i++)
        {
            standing.Add(match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-2f - radius, 0f, -1.5f + i)));
        }

        Vector3[] startedAt = [.. standing.Select(id => match.GetRobot(id).Position)];
        List<EntityId> walkers = [];
        for (int i = 0; i < 6; i++)
        {
            walkers.Add(match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-2.4f - (i % 2 * 1.2f), 0f, -5f - (i / 2 * 1.2f))));
        }

        Assert.Equal(walkers.Count, TestOrders.Move(match, [.. walkers], new Vector3(-2.6f, 0f, 6f)).Accepted);

        AssertStaysOutOfFootprints(match);
        Assert.Contains(standing.Zip(startedAt), pair => Vector3.Distance(match.GetRobot(pair.First).Position, pair.Second) > 0.1f);
    }

    /// <summary>Combat robots in a block four deep back along -x from <paramref name="front"/>, rows 1.2 m apart along z.</summary>
    private static List<EntityId> SpawnBlock(Match match, Vector3 front, int robots)
    {
        List<EntityId> group = [];
        for (int i = 0; i < robots; i++)
        {
            group.Add(match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, front + new Vector3(-(i % 4 * 1.2f), 0f, i / 4 * 1.2f)));
        }

        return group;
    }

    /// <summary>Runs until every Robot has stopped, checking on every tick that no body is inside a footprint.</summary>
    private static void AssertStaysOutOfFootprints(Match match)
    {
        float deepest = 0f;
        bool stopped = TestMatches.RunUntil(match, () =>
        {
            deepest = Math.Max(deepest, DeepestBody(match));
            return match.Robots.All(robot => !robot.Mover.IsMoving);
        }, MaxSeconds);

        Assert.True(stopped, "the Robots never arrived");
        Assert.True(deepest <= RoundingError, $"a Robot's body was {deepest:0.0000} m inside a footprint");
    }

    /// <summary>How far, in metres, the Robot body deepest inside a footprint is in it; at most zero when none is.</summary>
    private static float DeepestBody(Match match) =>
        match.Robots.Max(robot => match.Pathfinder.Footprints.Values.Max(footprint => robot.Radius - DistanceTo(footprint, robot)));

    /// <summary>How far the Robot's centre is from <paramref name="footprint"/>'s edge; zero inside it. The footprints here are not turned.</summary>
    private static float DistanceTo(NavFootprint footprint, RobotState robot)
    {
        float dx = Math.Max(Math.Abs(robot.Position.X - footprint.Center.X) - (footprint.Size.X * 0.5f), 0f);
        float dz = Math.Max(Math.Abs(robot.Position.Z - footprint.Center.Z) - (footprint.Size.Y * 0.5f), 0f);
        return MathF.Sqrt((dx * dx) + (dz * dz));
    }
}
