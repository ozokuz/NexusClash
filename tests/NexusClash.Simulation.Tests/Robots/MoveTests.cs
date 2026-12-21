using System;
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

        // A wall of HQs across the straight line, leaving a way round. Buildings, not a bare navmesh
        // obstacle, so a keyframe restores the wall with them.
        foreach (float z in (float[])[-6f, -2f, 2f, 6f])
        {
            match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(0f, 0f, z));
        }

        TestMatches.RunTicks(match, 1);

        RobotState state = match.GetRobot(robot);
        Assert.NotEqual(version, state.Mover.PathNavigationVersion);
        foreach (Vector3 corner in state.Mover.Path)
        {
            Assert.False(System.MathF.Abs(corner.X) < 1.9f && System.MathF.Abs(corner.Z) < 8f, $"path crosses the wall at {corner}");
        }

        Assert.True(TestMatches.RunUntil(match, () => !match.GetRobot(robot).Mover.IsMoving, 30f));
        Assert.True(match.GetRobot(robot).Position.X > 8f);
    }

    [Fact]
    public void ARobotAlreadyBesideACornerGoesRoundItInsteadOfThroughTheBuilding()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestMatches.Hq, Vector3.Zero);

        // Within reach of the HQ's south-west corner, on the west side: the way on is round that corner,
        // not straight at the next one.
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-2f, 0f, -1.6f));
        Assert.True(TestOrders.Move(match, [robot], new Vector3(10f, 0f, -1f)).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () =>
        {
            Vector3 at = match.GetRobot(robot).Position;
            Assert.False(System.MathF.Abs(at.X) < 1.95f && System.MathF.Abs(at.Z) < 1.95f, $"inside the HQ at {at}");
            return !match.GetRobot(robot).Mover.IsMoving;
        }, 10f));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachRobotOfAGroupMoveTakesASpotOnItsOwnSideSoNoPathsCross(bool queued)
    {
        Match match = TestMatches.OnFlatGround();
        List<EntityId> group = new();
        for (int i = 0; i < 12; i++)
        {
            group.Add(match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-10f - (i % 4) * 1.2f, 0f, -2f + (i / 4) * 1.2f)));
        }

        List<Vector3> starts = group.ConvertAll(id => match.GetRobot(id).Position);
        var point = new Vector3(10f, 0f, 0f);
        MatchOrder move = MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [.. group], point, -1f, 0f) with { Value = queued ? MatchOrder.QueuedFlag : 0 };
        Assert.Equal(group.Count, TestMatches.Order(match, SideId.Cyan, move).Accepted);

        List<Vector3> spots = group.ConvertAll(id => match.GetRobot(id).Mover.Destination);
        for (int i = 0; i < group.Count; i++)
        {
            for (int j = i + 1; j < group.Count; j++)
            {
                Assert.False(
                    Cross(starts[i], spots[i], starts[j], spots[j]),
                    $"Robot {group[i].Value} ({starts[i]} to {spots[i]}) crosses Robot {group[j].Value} ({starts[j]} to {spots[j]})");
            }
        }
    }

    [Fact]
    public void AStandingRobotHasNoPathLeft()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, Vector3.Zero);

        IReadOnlyList<Vector3> left = match.GetRobot(robot).Mover.RemainingPath;

        Assert.Empty(left);
        foreach (Vector3 _ in left)
        {
            Assert.Fail("a standing Robot has no waypoints left");
        }
    }

    /// <summary>True when the ground-plane segments a1-a2 and b1-b2 cross.</summary>
    private static bool Cross(Vector3 a1, Vector3 a2, Vector3 b1, Vector3 b2)
    {
        static float Side(Vector3 p, Vector3 q, Vector3 r) => ((q.X - p.X) * (r.Z - p.Z)) - ((q.Z - p.Z) * (r.X - p.X));
        return Side(a1, a2, b1) * Side(a1, a2, b2) < 0f && Side(b1, b2, a1) * Side(b1, b2, a2) < 0f;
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

    [Fact]
    public void ARobotRoundsACornerWhoseNextLegItCannotWalkStraightFromBesideIt()
    {
        // The path runs down the buildings' bare edges, but the Robot rounds a corner its radius out from
        // it, where the rest of the path may be out of sight behind the building beyond.
        AssertArrives(new(-10.65f, 0f, 5.53f), new(10.6f, 0f, -4.95f), (TestMatches.Turret, new(3f, 0f, 4f)), (TestMatches.Turret, new(1f, 0f, -2f)));
        AssertArrives(new(4.54f, 0f, -11.11f), new(-2.65f, 0f, 12.13f), (TestMatches.Hq, new(1f, 0f, -6f)), (TestMatches.Hq, new(-3f, 0f, 2f)));
    }

    [Fact]
    public void ARobotFindsItsWayThroughAnyLayoutOfBuildings()
    {
        // Before #47, some 1 in 70 such moves ended for good against a corner.
        for (int seed = 0; seed < 400; seed++)
        {
            Random random = new(seed);
            Match match = TestMatches.OnFlatGround();
            List<(int X, int Z, int Size)> placed = [];
            for (int i = 0; i < 2 + (seed % 9); i++)
            {
                int size = random.Next(3) == 0 ? 4 : 2;
                int x = random.Next(-8, 8 - size);
                int z = random.Next(-8, 8 - size);
                if (!placed.Exists(other => x < other.X + other.Size && other.X < x + size && z < other.Z + other.Size && other.Z < z + size))
                {
                    placed.Add((x, z, size));
                    match.AddBuilding(SideId.Orange, size == 4 ? TestMatches.Hq : TestMatches.Turret, new Vector3(x + (size * 0.5f), 0f, z + (size * 0.5f)));
                }
            }

            // From one side of the buildings to the other.
            float angle = random.NextSingle() * MathF.Tau;
            Vector3 from = new(MathF.Cos(angle) * 12f, 0f, MathF.Sin(angle) * 12f);
            EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, from);
            Assert.True(TestOrders.Move(match, SideId.Cyan, [robot], -from).Succeeded, $"layout {seed}: refused the move from {from}, buildings {string.Join(" ", placed)}");
            for (int tick = 0; tick < 20 * TickRate.TicksPerSecond && match.GetRobot(robot).Mover.IsMoving; tick++)
            {
                match.Step();
            }

            Assert.False(match.GetRobot(robot).Mover.IsMoving, $"layout {seed}: still at {match.GetRobot(robot).Position} on the way from {from}, buildings {string.Join(" ", placed)}");
        }
    }

    [Fact]
    public void ARobotRoundsACornerItsStraightWayClipsByAFewCentimetres()
    {
        // The straight-walk check lets a line clip a corner by up to its 5 cm nudge. Steering must get the
        // Robot round such a corner, however near it starts and at whatever angle it goes.
        Vector3 corner = new(1f, 0f, 1f);
        int clipping = 0;
        foreach (float clip in (float[])[0.01f, 0.02f, 0.03f, 0.04f, 0.049f])
        {
            foreach (float before in (float[])[0.3f, 0.5f, 1f, 2f, 4f])
            {
                for (int degrees = 5; degrees <= 85; degrees += 10)
                {
                    // Down past the corner of a building over the origin, the line passing inside it by the clip.
                    (float sin, float cos) = MathF.SinCos(degrees * MathF.PI / 180f);
                    Vector3 way = new(sin, 0f, -cos);
                    Vector3 nearest = corner - (new Vector3(cos, 0f, sin) * clip);
                    Vector3 from = nearest - (way * before);
                    Vector3 to = nearest + (way * 4f);

                    Match match = TestMatches.OnFlatGround();
                    match.AddBuilding(SideId.Orange, TestMatches.Turret, Vector3.Zero);
                    clipping += match.Pathfinder.IsStraightWalkable(from, to) ? 1 : 0;
                    EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, from);
                    Assert.True(TestOrders.Move(match, SideId.Cyan, [robot], to).Succeeded);
                    Assert.True(
                        TestMatches.RunUntil(match, () => !match.GetRobot(robot).Mover.IsMoving, 5f),
                        $"clip {clip}, {before} m before, {degrees} degrees: still at {match.GetRobot(robot).Position} on the way from {from} to {to}");
                }
            }
        }

        Assert.True(clipping > 0, "no line was both clipping the corner and called clear");
    }

    private static void AssertArrives(Vector3 from, Vector3 to, params (DefinitionId Definition, Vector3 Position)[] buildings)
    {
        Match match = TestMatches.OnFlatGround();
        foreach ((DefinitionId definition, Vector3 position) in buildings)
        {
            match.AddBuilding(SideId.Orange, definition, position);
        }

        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, from);
        Assert.True(TestOrders.Move(match, SideId.Cyan, [robot], to).Succeeded);

        // Some 25 m at 3 m/s.
        Assert.True(TestMatches.RunUntil(match, () => !match.GetRobot(robot).Mover.IsMoving, 11f), $"still at {match.GetRobot(robot).Position} on the way to {to}");
    }
}
