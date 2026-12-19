using System.Numerics;
using System;
using NexusClash.Simulation.Tests.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Movement;

/// <summary>
/// A Robot walks up over a Ramp to high ground, on the ground all the way, even when ordered to a
/// point given at height 0. Uses <see cref="TestElevationMaps.TwoLevelMap"/>.
/// </summary>
public sealed class ElevatedMoveTests
{
    [Fact]
    public void RobotsClimbTheRampAndStayOnTheGround()
    {
        Match match = CombatTestMatches.OnTwoLevelMap(uphillMissChance: 0f);
        MapTerrain terrain = match.Map!.Terrain;

        Vector3 cyanHq = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
        Assert.True(match.TrySampleNavMesh(cyanHq with { X = cyanHq.X + 5f }, 4f, out Vector3 byCyanHq));
        EntityId walker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, byCyanHq with { Y = 0f });
        Assert.Equal(0f, RobotOf(match, walker).Position.Y, 0.01f);
        Vector3 goal = new(14f, 0f, 4f);
        Assert.True(OrderTestMatches.Move(match, SideId.Cyan, [walker], goal).Succeeded);

        for (int i = 0; i < 60 * TickRate.TicksPerSecond && RobotOf(match, walker).IsMoving; i++)
        {
            ScenarioKeyframes.Step(match);
            Vector3 at = RobotOf(match, walker).Position;
            Assert.True(MathF.Abs(at.Y - terrain.HeightAt(at)) < 0.01f, $"Robot at {at} left the ground ({terrain.HeightAt(at)})");
        }

        Vector3 end = RobotOf(match, walker).Position;
        Assert.False(RobotOf(match, walker).IsMoving);
        Assert.True(new Vector2(end.X - goal.X, end.Z - goal.Z).Length() < 1.5f, $"Robot stopped at {end}");
        Assert.Equal(MapTerrain.LevelHeight, end.Y, 0.01f);
    }

    private static MatchView Spectate(Match match) => Observer.Observe(match, Viewer.Spectator);

    private static RobotView RobotOf(Match match, EntityId robot)
    {
        Assert.True(Spectate(match).TryGetRobot(robot, out RobotView view));
        return view;
    }
}
