using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Navigation;

/// <summary>
/// The DotRecast pathfinder on authored terrain: obstacles block and unblock paths, nearest points
/// snap onto walkable ground, Cliffs and Ramps follow the Map generator's agent size, identical
/// inputs give identical paths, a restore gives the same paths as the changes it replays, and an
/// obstacle change rebuilds only the tiles it touches.
/// </summary>
public sealed class PathfinderTests
{
    private const float Epsilon = 0.01f;

    [Fact]
    public void TerrainWallsRunRoundTheMapsEdgeFacingInAndIgnoreFootprints()
    {
        var terrain = MapTerrain.CreateFlat(48, 16);
        DotRecastPathfinder pathfinder = new(terrain);
        Vector2 min = terrain.Origin;
        Vector2 max = terrain.Origin + terrain.Size;
        Vector2 centre = (min + max) * 0.5f;

        float length = 0f;
        foreach (NavWall wall in pathfinder.TerrainWalls)
        {
            Vector2 start = new(wall.Start.X, wall.Start.Z);
            Vector2 end = new(wall.End.X, wall.End.Z);
            length += Vector2.Distance(start, end);
            foreach (Vector2 point in (Vector2[])[start, end])
            {
                float fromEdge = System.MathF.Min(System.MathF.Min(point.X - min.X, max.X - point.X), System.MathF.Min(point.Y - min.Y, max.Y - point.Y));
                Assert.InRange(fromEdge, MapTerrain.AgentRadius - 0.3f, MapTerrain.AgentRadius + 0.3f);
            }

            // The walkable side is on the right going from Start to End (X right, Z up): towards the middle here.
            Vector2 along = end - start;
            var right = Vector2.Normalize(new Vector2(along.Y, -along.X));
            Vector2 middle = (start + end) * 0.5f;
            Assert.True(Vector2.Distance(middle + right, centre) < Vector2.Distance(middle, centre), $"wall {start} → {end} faces out");
        }

        Assert.InRange(length, 2f * (48f + 16f) - 4f, 2f * (48f + 16f));

        NavWall[] before = [.. pathfinder.TerrainWalls];
        pathfinder.SetFootprint(new EntityId(1), new NavFootprint(Vector3.Zero, new Vector2(4f, 4f)));
        pathfinder.ApplyChanges();
        Assert.Equal(before, pathfinder.TerrainWalls);
    }

    [Fact]
    public void AnObstacleAcrossTheMapBlocksThePathAndRemovingItReopensIt()
    {
        DotRecastPathfinder pathfinder = new(MapTerrain.CreateFlat(48, 16));
        Vector3 from = new(-15f, 0f, 0f);
        Vector3 to = new(15f, 0f, 0f);
        Assert.True(pathfinder.FindPath(from, to).IsComplete);

        pathfinder.SetFootprint(new EntityId(7), new NavFootprint(Vector3.Zero, new Vector2(2f, 20f)));
        pathfinder.ApplyChanges();

        NavPath blocked = pathfinder.FindPath(from, to);
        Assert.False(blocked.IsComplete);
        Assert.True(blocked.Corners[^1].X < -1f + Epsilon, $"the blocked path should stop before the wall, not at {blocked.Corners[^1]}");
        Assert.Equal(1, pathfinder.NavigationVersion);

        Assert.True(pathfinder.RemoveFootprint(new EntityId(7)));
        pathfinder.ApplyChanges();

        NavPath reopened = pathfinder.FindPath(from, to);
        Assert.True(reopened.IsComplete);
        Assert.Equal(2, reopened.Corners.Count);
        Assert.Equal(2, pathfinder.NavigationVersion);
    }

    /// <summary>A row of blocked cells across the Map, a rock in the middle of it. The rock goes: the way is open, nothing walls it off any more, and a restore gives the same ground.</summary>
    [Fact]
    public void GroundUnderARockOpensAndComesBackWithARestore()
    {
        var terrain = MapTerrain.CreateFlat(48, 16);
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            terrain.SetBlocked(terrain.Index(24, z), true);
            terrain.SetBlocked(terrain.Index(25, z), true);
        }

        NavFootprint rock = new(new Vector3(1f, 0f, 0f), new Vector2(2f, 2f));
        KeyValuePair<EntityId, NavFootprint> house = new(new EntityId(1), new NavFootprint(new Vector3(-5f, 0f, 1f), new Vector2(2f, 3f)));
        Vector3 from = new(-15f, 0f, 3f);
        Vector3 to = new(15f, 0f, -3f);
        DotRecastPathfinder played = new(terrain);
        DotRecastPathfinder restored = played.Clone();
        NavWall[] closed = [.. played.TerrainWalls];
        played.SetFootprint(house.Key, house.Value);
        played.ApplyChanges();
        Assert.False(played.FindPath(from, to).IsComplete);

        played.SetOpened([rock]);
        played.ApplyChanges();

        NavPath through = played.FindPath(from, to);
        Assert.True(through.IsComplete);
        Assert.True(played.IsStraightWalkable(new Vector3(-2f, 0f, 0f), new Vector3(4f, 0f, 0f)));
        Assert.Contains(closed, IsAcrossTheWay);
        Assert.DoesNotContain(played.TerrainWalls, IsAcrossTheWay);
        Assert.True(played.LastRebuiltTiles.Count < played.TileCount);

        restored.SetOpened([rock]);
        restored.Restore([house], [], 2);
        Assert.Equal(through.Corners, restored.FindPath(from, to).Corners);
        Assert.Equal(played.TerrainWalls, restored.TerrainWalls);
        restored.SetOpened([]);
        restored.Restore([], [], 0);
        Assert.False(restored.FindPath(from, to).IsComplete);
        Assert.Equal(closed, restored.TerrainWalls);

        static bool IsAcrossTheWay(NavWall wall) => System.MathF.Abs(wall.Start.X - 1f) < 2f && wall.Start.X == wall.End.X && wall.Start.Z * wall.End.Z < 0f;
    }

    [Fact]
    public void APathGoesAroundAnObstacleInTheWay()
    {
        DotRecastPathfinder pathfinder = new(MapTerrain.CreateFlat(48, 32));
        pathfinder.SetFootprint(new EntityId(1), new NavFootprint(Vector3.Zero, new Vector2(6f, 6f)));
        pathfinder.ApplyChanges();

        NavPath path = pathfinder.FindPath(new Vector3(-15f, 0f, 0f), new Vector3(15f, 0f, 0f));

        Assert.True(path.IsComplete);
        Assert.True(path.Corners.Count > 2, "the path should turn at the obstacle's corners");
        for (int i = 1; i < path.Corners.Count; i++)
        {
            for (int step = 0; step <= 50; step++)
            {
                var point = Vector3.Lerp(path.Corners[i - 1], path.Corners[i], step / 50f);
                Assert.False(
                    System.MathF.Abs(point.X) < 3f - Epsilon && System.MathF.Abs(point.Z) < 3f - Epsilon,
                    $"the path crosses the obstacle at {point}");
            }
        }
    }

    /// <summary>A wall across the Map with a gate in it. Whoever it is shut for can't get through, ends before it, and can't stand in it; for everybody else it is as if it were open.</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void AShutWayIsClosedOnlyToThoseItIsShutFor(int keeper, bool isOpenToAll)
    {
        DotRecastPathfinder pathfinder = new(MapTerrain.CreateFlat(48, 16));
        pathfinder.SetFootprint(new EntityId(1), new NavFootprint(new Vector3(0f, 0f, -5f), new Vector2(1f, 7f)));
        pathfinder.SetFootprint(new EntityId(2), new NavFootprint(new Vector3(0f, 0f, 0f), new Vector2(1f, 3f), PassWidth: 1.5f, Keeper: keeper));
        pathfinder.SetFootprint(new EntityId(3), new NavFootprint(new Vector3(0f, 0f, 5f), new Vector2(1f, 7f)));
        pathfinder.ApplyChanges();
        Vector3 from = new(-15f, 0f, 3f);
        Vector3 to = new(15f, 0f, -3f);
        const ushort enemy = 1 << 1;
        const ushort friend = 1 << 2;

        Assert.True(pathfinder.FindPath(from, to).IsComplete);
        Assert.True(pathfinder.FindPath(from, to, friend).IsComplete);
        Assert.Equal(pathfinder.IslandAt(from, friend), pathfinder.IslandAt(to, friend));

        NavPath kept = pathfinder.FindPath(from, to, enemy);
        Assert.Equal(isOpenToAll, kept.IsComplete);
        Assert.Equal(isOpenToAll, pathfinder.IslandAt(from, enemy) == pathfinder.IslandAt(to, enemy));
        Assert.Equal(isOpenToAll, pathfinder.IsStraightWalkable(new Vector3(-3f, 0f, 0f), new Vector3(3f, 0f, 0f), enemy));
        Assert.True(pathfinder.TryFindNearestPoint(Vector3.Zero, out Vector3 nearest, closed: enemy));
        Assert.Equal(isOpenToAll, System.MathF.Abs(nearest.X) < 0.4f);
    }

    [Fact]
    public void ARotatedObstacleBlocksItsTurnedFootprint()
    {
        DotRecastPathfinder pathfinder = new(MapTerrain.CreateFlat(48, 16));
        // A wall 2 m thick and 20 m long, along X until turned a quarter turn to lie across the Map.
        pathfinder.SetFootprint(new EntityId(3), new NavFootprint(Vector3.Zero, new Vector2(20f, 2f), System.MathF.PI * 0.5f));
        pathfinder.ApplyChanges();

        Assert.False(pathfinder.FindPath(new Vector3(-15f, 0f, 0f), new Vector3(15f, 0f, 0f)).IsComplete);
    }

    [Fact]
    public void TheNearestPointSnapsOutOfAnObstacleOntoTheGround()
    {
        DotRecastPathfinder pathfinder = new(MapTerrain.CreateFlat(32, 32));
        pathfinder.SetFootprint(new EntityId(1), new NavFootprint(new Vector3(4f, 0f, 4f), new Vector2(4f, 4f)));
        pathfinder.ApplyChanges();

        Assert.True(pathfinder.TryFindNearestPoint(new Vector3(4.5f, 1.5f, 4.2f), out Vector3 nearest));

        Assert.True(
            System.MathF.Abs(nearest.X - 4f) >= 2f - Epsilon || System.MathF.Abs(nearest.Z - 4f) >= 2f - Epsilon,
            $"{nearest} is still inside the obstacle");
        Assert.Equal(0f, nearest.Y, 0.3f);
    }

    [Fact]
    public void TheNearestPointSnapsOffBlockedCellsAndOntoTheRightLevel()
    {
        var terrain = MapTerrain.CreateFlat(32, 32);
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 0; x < terrain.CellsX; x++)
            {
                if (x >= 20)
                {
                    terrain.SetLevel(terrain.Index(x, z), 1);
                }
                else if (x is >= 6 and < 10 && z is >= 6 and < 10)
                {
                    terrain.SetBlocked(terrain.Index(x, z), true);
                }
            }
        }

        DotRecastPathfinder pathfinder = new(terrain);

        Vector3 blocked = terrain.CellCenter(7, 7);
        Assert.True(pathfinder.TryFindNearestPoint(blocked, out Vector3 offBlocked));
        Assert.True(terrain.IsWalkableAt(offBlocked), $"{offBlocked} is on a blocked cell");

        Vector3 high = terrain.CellCenter(26, 16) + new Vector3(0f, MapTerrain.LevelHeight + 0.6f, 0f);
        Assert.True(pathfinder.TryFindNearestPoint(high, out Vector3 onHigh));
        Assert.Equal(MapTerrain.LevelHeight, onHigh.Y, 0.3f);

        Assert.False(pathfinder.TryFindNearestPoint(new Vector3(200f, 0f, 200f), out _));
    }

    [Fact]
    public void ACliffBlocksPathsBetweenLevelsAndARampJoinsThem()
    {
        Vector3 low = new(-10f, 0f, 0f);
        Vector3 high = new(10f, MapTerrain.LevelHeight, 0f);

        DotRecastPathfinder cliffOnly = new(SteppedTerrain(withRamp: false));
        Assert.False(cliffOnly.FindPath(low, high).IsComplete);

        MapTerrain terrain = SteppedTerrain(withRamp: true);
        NavPath overRamp = new DotRecastPathfinder(terrain).FindPath(low, high);
        Assert.True(overRamp.IsComplete);
        Assert.Contains(overRamp.Corners, corner => corner.Y > 0.2f && corner.Y < MapTerrain.LevelHeight - 0.2f
            || terrain.IsRamp(CellOf(terrain, corner)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ACorridorIsOpenExactlyWhenTheMapGeneratorsGroundPathsUseIt(int corridorCells)
    {
        // Two open rooms joined by a corridor through a solid wall. The navmesh's agent radius and
        // the generator's reachability rule come from MapTerrain, so they agree on narrow gaps.
        var terrain = MapTerrain.CreateFlat(40, 24);
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 18; x < 22; x++)
            {
                if (z < 12 || z >= 12 + corridorCells)
                {
                    terrain.SetBlocked(terrain.Index(x, z), true);
                }
            }
        }

        int source = terrain.Index(5, 12);
        int target = terrain.Index(34, 12);
        bool generatorReaches = GroundDistanceField.From(terrain, source).IsReachable(target);
        bool navmeshReaches = new DotRecastPathfinder(terrain).FindPath(terrain.CellCenter(source), terrain.CellCenter(target)).IsComplete;

        Assert.Equal(generatorReaches, navmeshReaches);
    }

    [Fact]
    public void IdenticalInputsGiveIdenticalPathsWhateverOrderObstaclesArrive()
    {
        GeneratedMap map = ElevatedMap();
        List<KeyValuePair<EntityId, NavFootprint>> obstacles = ObstaclesAround(map);

        DotRecastPathfinder inOrder = new(map.Terrain);
        foreach (KeyValuePair<EntityId, NavFootprint> entry in obstacles)
        {
            inOrder.SetFootprint(entry.Key, entry.Value);
        }

        inOrder.ApplyChanges();

        DotRecastPathfinder reversed = new(map.Terrain);
        foreach (KeyValuePair<EntityId, NavFootprint> entry in Enumerable.Reverse(obstacles))
        {
            reversed.SetFootprint(entry.Key, entry.Value);
            reversed.ApplyChanges();
        }

        AssertSamePaths(map, inOrder, reversed);
    }

    [Fact]
    public void RebuildingAfterARestoreGivesTheSamePathsAsTheChangesItReplaces()
    {
        GeneratedMap map = ElevatedMap();
        List<KeyValuePair<EntityId, NavFootprint>> obstacles = ObstaclesAround(map);

        DotRecastPathfinder live = new(map.Terrain);
        foreach (KeyValuePair<EntityId, NavFootprint> entry in obstacles)
        {
            live.SetFootprint(entry.Key, entry.Value);
            live.ApplyChanges();
        }

        // Some come down, one moves, and a new one goes up in the same batch.
        live.RemoveFootprint(obstacles[0].Key);
        live.RemoveFootprint(obstacles[3].Key);
        live.SetFootprint(obstacles[5].Key, obstacles[5].Value with { Center = obstacles[5].Value.Center + new Vector3(2f, 0f, 1f) });
        live.SetFootprint(new EntityId(999), new NavFootprint(map.Terrain.GroundPoint(map.Terrain.Index(map.Terrain.CellsX / 2, map.Terrain.CellsZ / 2)), new Vector2(3f, 3f)));
        live.ApplyChanges();

        var keyframe = live.Footprints.ToDictionary(entry => entry.Key, entry => entry.Value);
        DotRecastPathfinder restored = new(map.Terrain);
        restored.Restore(keyframe, [], live.NavigationVersion);

        Assert.Equal(live.NavigationVersion, restored.NavigationVersion);
        AssertSamePaths(map, live, restored);

        // Restoring over a live pathfinder (rewinding a Replay) gives the same again.
        DotRecastPathfinder rewound = new(map.Terrain);
        rewound.SetFootprint(new EntityId(12345), new NavFootprint(map.PlayerHq, new Vector2(8f, 8f)));
        rewound.ApplyChanges();
        rewound.Restore(keyframe, [], live.NavigationVersion);
        AssertSamePaths(map, live, rewound);
    }

    [Fact]
    public void AddingOrRemovingOneBuildingRebuildsOnlyTheTilesItTouches()
    {
        // 64 x 64 m: four by four tiles of 16 m, with tile edges at -32, -16, 0, 16 and 32.
        DotRecastPathfinder pathfinder = new(MapTerrain.CreateFlat(64, 64));
        Assert.Equal(16, pathfinder.TileCount);

        pathfinder.SetFootprint(new EntityId(1), new NavFootprint(new Vector3(-24f, 0f, 8f), new Vector2(4f, 4f)));
        pathfinder.ApplyChanges();
        Assert.Equal(new[] { new NavTile(0, 2) }, pathfinder.LastRebuiltTiles);

        pathfinder.RemoveFootprint(new EntityId(1));
        pathfinder.ApplyChanges();
        Assert.Equal(new[] { new NavTile(0, 2) }, pathfinder.LastRebuiltTiles);

        // A building straddling a tile edge rebuilds the tiles on both sides.
        pathfinder.SetFootprint(new EntityId(2), new NavFootprint(new Vector3(0f, 0f, 8f), new Vector2(4f, 4f)));
        pathfinder.ApplyChanges();
        Assert.Equal(new[] { new NavTile(1, 2), new NavTile(2, 2) }, pathfinder.LastRebuiltTiles);
    }

    [Fact]
    public void ARestoreRebuildsOnlyTheTilesWhoseObstaclesChanged()
    {
        // 64 x 64 m: four by four tiles of 16 m, with tile edges at -32, -16, 0, 16 and 32.
        NavFootprint kept = new(new Vector3(-24f, 0f, 8f), new Vector2(4f, 4f));
        NavFootprint moving = new(new Vector3(24f, 0f, -24f), new Vector2(4f, 4f));
        NavFootprint leaving = new(new Vector3(-24f, 0f, -24f), new Vector2(4f, 4f));
        DotRecastPathfinder pathfinder = new(MapTerrain.CreateFlat(64, 64));
        pathfinder.SetFootprint(new EntityId(1), kept);
        pathfinder.SetFootprint(new EntityId(2), moving);
        pathfinder.SetFootprint(new EntityId(3), leaving);
        pathfinder.ApplyChanges();

        // Obstacle 2 moves a tile up, obstacle 3 is gone and obstacle 4 is new; obstacle 1 stays put.
        NavFootprint moved = moving with { Center = new Vector3(24f, 0f, -8f) };
        NavFootprint arriving = new(new Vector3(24f, 0f, 24f), new Vector2(4f, 4f));
        Dictionary<EntityId, NavFootprint> keyframe = new()
        {
            [new EntityId(1)] = kept,
            [new EntityId(2)] = moved,
            [new EntityId(4)] = arriving,
        };
        pathfinder.Restore(keyframe, [], 7);

        Assert.Equal(new[] { new NavTile(0, 0), new NavTile(3, 0), new NavTile(3, 1), new NavTile(3, 3) }, pathfinder.LastRebuiltTiles);
        Assert.Equal(7, pathfinder.NavigationVersion);
        DotRecastPathfinder fresh = new(MapTerrain.CreateFlat(64, 64));
        fresh.Restore(keyframe, [], 7);
        for (float x = -28f; x <= 28f; x += 8f)
        {
            Vector3 from = new(x, 0f, -28f);
            Vector3 to = new(-x, 0f, 28f);
            Assert.Equal(fresh.FindPath(from, to).Corners, pathfinder.FindPath(from, to).Corners);
        }

        // Restoring the same obstacles again voxelises nothing.
        pathfinder.Restore(keyframe, [], 7);
        Assert.Empty(pathfinder.LastRebuiltTiles);
    }

    [Fact]
    public void ARestoreOverUnappliedChangesRebuildsAgainstWhatTheNavmeshHolds()
    {
        NavFootprint baked = new(new Vector3(-24f, 0f, 8f), new Vector2(4f, 4f));
        DotRecastPathfinder pathfinder = new(MapTerrain.CreateFlat(64, 64));
        pathfinder.SetFootprint(new EntityId(1), baked);
        pathfinder.ApplyChanges();

        // Removed but not applied: the navmesh still holds it, and the keyframe has it back.
        pathfinder.RemoveFootprint(new EntityId(1));
        pathfinder.SetFootprint(new EntityId(2), new NavFootprint(new Vector3(24f, 0f, 24f), new Vector2(4f, 4f)));
        pathfinder.Restore(new Dictionary<EntityId, NavFootprint> { [new EntityId(1)] = baked }, [], 1);

        Assert.Empty(pathfinder.LastRebuiltTiles);
        Assert.Empty(pathfinder.PendingRemovals);
        pathfinder.ApplyChanges();
        Assert.Empty(pathfinder.LastRebuiltTiles);
        Assert.Equal(1, pathfinder.NavigationVersion);
    }

    [Fact]
    public void ApplyingWithoutChangesKeepsTheNavigationVersion()
    {
        DotRecastPathfinder pathfinder = new(MapTerrain.CreateFlat(32, 32));
        NavFootprint obstacle = new(new Vector3(4f, 0f, 4f), new Vector2(2f, 2f));
        pathfinder.SetFootprint(new EntityId(1), obstacle);
        pathfinder.ApplyChanges();

        pathfinder.ApplyChanges();
        pathfinder.SetFootprint(new EntityId(1), obstacle);
        pathfinder.ApplyChanges();
        Assert.False(pathfinder.RemoveFootprint(new EntityId(2)));
        pathfinder.ApplyChanges();

        Assert.Equal(1, pathfinder.NavigationVersion);
    }

    /// <summary>Level 0 west of x = 0 and level 1 east of it, with an optional Ramp up eastwards at the south.</summary>
    private static MapTerrain SteppedTerrain(bool withRamp)
    {
        var terrain = MapTerrain.CreateFlat(40, 24);
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 20; x < terrain.CellsX; x++)
            {
                terrain.SetLevel(terrain.Index(x, z), 1);
            }
        }

        if (withRamp)
        {
            terrain.AddRamp(new MapRamp(0, 14, 2, 6, 3, RampUphill.PlusX));
        }

        return terrain;
    }

    private static int CellOf(MapTerrain terrain, Vector3 point)
    {
        terrain.TryWorldToCell(point, out int x, out int z);
        return terrain.Index(SimMath.Clamp(x, 0, terrain.CellsX - 1), SimMath.Clamp(z, 0, terrain.CellsZ - 1));
    }

    private static GeneratedMap ElevatedMap()
    {
        MapSettings settings = TestMapSettings.Standard(MapShape.Square, 112, 112) with { ElevationLevels = 2, ElevationCoverage = 40, ObstacleDensity = 30 };
        MapGenerationResult result = MapGenerator.Generate(settings, 4242, TestMapRules.Shipped() with { Format = MatchFormat.FreeForAllFour });
        Assert.True(result.Succeeded, result.FailureReason);
        return result.Map;
    }

    /// <summary>Building-like footprints on each Cluster's first Deposit, as obstacles keyed by made-up entity ids.</summary>
    private static List<KeyValuePair<EntityId, NavFootprint>> ObstaclesAround(GeneratedMap map)
    {
        List<KeyValuePair<EntityId, NavFootprint>> obstacles = new();
        int id = 100;
        foreach (GeneratedCluster cluster in map.Clusters)
        {
            obstacles.Add(new(new EntityId(id), new NavFootprint(cluster.Deposits[0], new Vector2(3f, 2f), id % 3 * 0.4f)));
            id += 7;
        }

        Assert.True(obstacles.Count >= 6);
        return obstacles;
    }

    /// <summary>Paths between every pair of HQs and from each HQ to every Cluster are equal to the bit.</summary>
    private static void AssertSamePaths(GeneratedMap map, IPathfinder expected, IPathfinder actual)
    {
        var points = MatchFormats.Sides(MatchFormat.FreeForAllFour).Select(map.GetHqPosition).ToList();
        var targets = points.Concat(map.Clusters.Select(cluster => cluster.Deposits[0] + new Vector3(3f, 0f, 3f))).ToList();
        int compared = 0;
        foreach (Vector3 from in points)
        {
            foreach (Vector3 to in targets)
            {
                NavPath a = expected.FindPath(from, to);
                NavPath b = actual.FindPath(from, to);
                Assert.Equal(a.IsComplete, b.IsComplete);
                Assert.Equal(a.Corners, b.Corners);
                compared += a.Corners.Count;
            }
        }

        Assert.True(compared > 0);
    }

    [Fact]
    public void CloningABasePathfinderGivesIndependentCopiesWithIdenticalPaths()
    {
        GeneratedMap map = ElevatedMap();
        DotRecastPathfinder original = new(map.Terrain);
        DotRecastPathfinder first = original.Clone();
        DotRecastPathfinder second = original.Clone();

        AssertSamePaths(map, original, first);

        // Carving footprints across multiple tiles in one clone rewrites its link heads without
        // affecting the base pathfinder or another clone.
        List<KeyValuePair<EntityId, NavFootprint>> obstacles = ObstaclesAround(map);
        foreach (KeyValuePair<EntityId, NavFootprint> entry in obstacles)
        {
            first.SetFootprint(entry.Key, entry.Value);
        }

        first.ApplyChanges();

        Assert.Empty(original.Footprints);
        Assert.Empty(second.Footprints);
        AssertSamePaths(map, original, second);
        Assert.Throws<System.InvalidOperationException>(() => first.Clone());
    }

    [Theory]
    [InlineData(2f)]
    [InlineData(3f)]
    [InlineData(4f)]
    public void NoWalkStraightThroughAFootprintIsWalkable(float size)
    {
        // The footprint stands in several places, since how the navmesh is cut into polygons round it depends on where it is.
        foreach (float corner in (float[])[0f, 1f, 5f, 13f])
        {
            DotRecastPathfinder pathfinder = new(MapTerrain.CreateFlat(64, 64));
            pathfinder.SetFootprint(new EntityId(1), new NavFootprint(new Vector3(corner + (size * 0.5f), 0f, corner + (size * 0.5f)), new Vector2(size, size)));
            pathfinder.ApplyChanges();

            // From a quarter of a metre off one face to the opposite face: straight across, and slanting up to nearly corner to corner.
            for (float from = 0.1f; from < 0.95f; from += 0.1f)
            {
                for (float to = 0.1f; to < 0.95f; to += 0.1f)
                {
                    Vector3 start = new(corner + (size * from), 0f, corner - 0.25f);
                    Vector3 end = new(corner + (size * to), 0f, corner + size);
                    Assert.False(pathfinder.IsStraightWalkable(start, end), $"walkable from {start} to {end} through the footprint at {corner}");
                }
            }
        }
    }

    [Fact]
    public void AWalkAlongAFootprintsFaceIsWalkable()
    {
        DotRecastPathfinder pathfinder = new(MapTerrain.CreateFlat(64, 64));
        pathfinder.SetFootprint(new EntityId(1), new NavFootprint(new Vector3(7f, 0f, 7f), new Vector2(4f, 4f)));
        pathfinder.ApplyChanges();

        // Corner to corner on the bare edge, and past both corners.
        Assert.True(pathfinder.IsStraightWalkable(new Vector3(5f, 0f, 5f), new Vector3(9f, 0f, 5f)));
        Assert.True(pathfinder.IsStraightWalkable(new Vector3(3f, 0f, 5f), new Vector3(12f, 0f, 5f)));
        Assert.True(pathfinder.IsStraightWalkable(new Vector3(9f, 0f, 12f), new Vector3(9f, 0f, 3f)));
    }
}
