using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Robots;

/// <summary>Robots walk their paths to the point, a group spreads over distinct spots, and a path is found again when the navmesh changes.</summary>
public sealed class MoveTests
{
    [Fact]
    public void ARobotWalksToThePointAndStops()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-8f, 0f, -8f));

        OrderOutcome outcome = TestOrders.Move(match, [robot], new Vector3(8f, 0f, 6f));

        Assert.True(outcome.Succeeded);
        Assert.Equal(1, outcome.Accepted);
        Assert.True(match.GetRobot(robot).Mover.IsMoving);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetRobot(robot).Mover.IsMoving, 15f));
        Vector3 at = match.GetRobot(robot).Position;
        Assert.True(Vector2.Distance(new Vector2(at.X, at.Z), new Vector2(8f, 6f)) < 0.6f, $"stopped at {at}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMoveThatGivesNoStoppingDistanceStopsAtTheRulesOne(bool queued)
    {
        Match match = OnFlatGroundStoppingAt(3f);
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-8f, 0f, 0f));
        var point = new Vector3(8f, 0f, 0f);

        MatchOrder move = MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [robot], point, -1f, 0f) with { Value = queued ? MatchOrder.QueuedFlag : 0 };
        Assert.True(TestMatches.Order(match, SideId.Cyan, move).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => match.IsRobotIdle(robot), 15f));
        Vector3 at = match.GetRobot(robot).Position;
        Assert.InRange(Vector2.Distance(new Vector2(at.X, at.Z), new Vector2(point.X, point.Z)), 2.5f, 3.1f);
    }

    [Fact]
    public void AnUnreachablePointIsRefused()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, Vector3.Zero);

        OrderOutcome outcome = TestOrders.Move(match, [robot], new Vector3(500f, 0f, 0f));

        Assert.Equal(0, outcome.Accepted);
        Assert.Equal(1, outcome.Refused);
        Assert.False(match.GetRobot(robot).Mover.IsMoving);
    }

    [Fact]
    public void AGroupMoveSpreadsItsRobotsOverDistinctSpotsAndEveryOneStops()
    {
        Match match = TestMatches.OnFlatGround();
        List<EntityId> group = new();
        for (int i = 0; i < 8; i++)
        {
            group.Add(match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-10f + (i % 4) * 1.2f, 0f, -10f + (i / 4) * 1.2f)));
        }

        OrderOutcome outcome = TestOrders.Move(match, [.. group], new Vector3(6f, 0f, 6f));

        Assert.Equal(group.Count, outcome.Accepted);
        AssertSpread(group.ConvertAll(id => match.GetRobot(id).Mover.Destination), 0.85f);
        Assert.True(TestMatches.RunUntil(match, () => group.TrueForAll(id => !match.GetRobot(id).Mover.IsMoving), 30f));
        List<Vector3> positions = group.ConvertAll(id => match.GetRobot(id).Position);
        AssertSpread(positions, 0.6f);
        foreach (Vector3 at in positions)
        {
            Assert.True(Vector2.Distance(new Vector2(at.X, at.Z), new Vector2(6f, 6f)) < 5f, $"stopped at {at}");
        }
    }

    [Fact]
    public void AGroupMoveUsesTheSpacingAsked()
    {
        Match match = TestMatches.OnFlatGround();
        List<EntityId> group = new();
        for (int i = 0; i < 4; i++)
        {
            group.Add(match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-10f + i * 1.2f, 0f, -10f)));
        }

        Assert.True(TestOrders.Move(match, [.. group], new Vector3(4f, 0f, 4f), spacing: 3f).Succeeded);

        AssertSpread(group.ConvertAll(id => match.GetRobot(id).Mover.Destination), 2.5f);
    }

    [Fact]
    public void ARobotFindsItsPathAgainWhenAnObstacleBlocksIt()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-10f, 0f, 0f));
        Assert.True(TestOrders.Move(match, [robot], new Vector3(10f, 0f, 0f)).Succeeded);
        TestMatches.RunTicks(match, 4);
        int version = match.GetRobot(robot).Mover.PathNavigationVersion;

        // A wall across the straight line, leaving a way round.
        match.Pathfinder.SetObstacle(new EntityId(-1), new NavObstacle(new Vector3(0f, 0f, 0f), new Vector2(2f, 16f)));
        match.Pathfinder.ApplyChanges();
        TestMatches.RunTicks(match, 1);

        RobotState state = match.GetRobot(robot);
        Assert.NotEqual(version, state.Mover.PathNavigationVersion);
        foreach (Vector3 corner in state.Mover.Path)
        {
            Assert.False(System.MathF.Abs(corner.X) < 1f && System.MathF.Abs(corner.Z) < 8f, $"path crosses the wall at {corner}");
        }

        Assert.True(TestMatches.RunUntil(match, () => !match.GetRobot(robot).Mover.IsMoving, 30f));
        Assert.True(match.GetRobot(robot).Position.X > 8f);
    }

    private static void AssertSpread(IReadOnlyList<Vector3> points, float apart)
    {
        for (int i = 0; i < points.Count; i++)
        {
            for (int j = i + 1; j < points.Count; j++)
            {
                float distance = Vector2.Distance(new Vector2(points[i].X, points[i].Z), new Vector2(points[j].X, points[j].Z));
                Assert.True(distance >= apart, $"{points[i]} and {points[j]} are only {distance:0.00} m apart");
            }
        }
    }

    /// <summary>A match on flat ground whose rules stop a Move <paramref name="stoppingDistance"/> metres short when the order names no distance.</summary>
    private static Match OnFlatGroundStoppingAt(float stoppingDistance)
    {
        MatchDefinitions shipped = TestMatches.Definitions();
        MatchDefinitions definitions = new(
            shipped.Rules with { MoveStoppingDistance = stoppingDistance }, shipped.BotTuning, shipped.Goods, shipped.Robots, shipped.Buildings, shipped.Recipes);
        var settings = new MatchStartSettings(MatchFormat.OneVsOne, 7) { FogOfWar = false, MapSize = new Vector2(32f, 32f) };
        return new Match(settings, definitions, new DotRecastPathfinder(MapTerrain.CreateFlat(32, 32)));
    }
}
