using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>
/// Seam tests for Elevation levels, Cliffs and Ramps in <see cref="MapGenerator"/> (#106): Flat
/// keeps the old Map; raised Maps cover about the chosen share in up to the chosen number of
/// levels; Cliffs block ground paths and Ramps join adjacent levels, so every level, Cluster and HQ
/// can be reached; HQs stand on level ground clear of Ramps.
/// </summary>
public sealed class MapElevationTests
{
    private const int SeedsPerShape = 8;

    // Raised ground leaves less room, so these are a little larger than the Flat validity maps.
    private static readonly MapSettings[] _shapes =
    {
        TestMapSettings.Standard(MapShape.Square, 120, 120),
        TestMapSettings.Standard(MapShape.Rectangle, 144, 104),
        TestMapSettings.Standard(MapShape.Round, 128, 128),
        TestMapSettings.Standard(MapShape.Hourglass, 120, 160),
        TestMapSettings.Standard(MapShape.Irregular, 136, 120)
    };

    [Fact]
    public void FlatOrZeroCoverageGivesTheSameMapAsBefore()
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        GeneratedMap before = MapGenerator.Generate(TestMapSettings.Default, 9001, rules).Map!;

        foreach (MapSettings flat in new[]
        {
            TestMapSettings.Default with { ElevationLevels = 3, ElevationCoverage = 0 },
            TestMapSettings.Default with { ElevationLevels = 0, ElevationCoverage = 40 }
        })
        {
            GeneratedMap map = MapGenerator.Generate(flat, 9001, rules).Map!;

            Assert.Equal(before.PlayerHq, map.PlayerHq);
            Assert.Equal(before.OrangeHq, map.OrangeHq);
            Assert.Equal(before.Clusters.Count, map.Clusters.Count);
            for (int c = 0; c < map.Clusters.Count; c++)
            {
                Assert.Equal(before.Clusters[c].Deposits, map.Clusters[c].Deposits);
            }

            Assert.Empty(map.Terrain.Ramps);
            Assert.Equal(0, map.Terrain.MaxLevel);
            Assert.Equal(0f, map.Terrain.HeightAt(map.PlayerHq));
        }
    }

    [Fact]
    public void RaisedMapsCoverAboutTheChosenShareInUpToTheChosenLevels()
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        foreach (int levels in new[] { 1, 2, 3 })
        {
            MapSettings settings = TestMapSettings.Standard(MapShape.Square, 128, 128) with { ElevationLevels = levels, ElevationCoverage = 35 };
            MapTerrain terrain = MapGenerator.Generate(settings, 4200 + levels, rules).Map!.Terrain;

            int inside = 0;
            int raised = 0;
            for (int i = 0; i < terrain.CellCount; i++)
            {
                if (!terrain.IsInside(i))
                {
                    continue;
                }

                inside++;
                if (terrain.LevelAt(i) > 0 || terrain.IsRamp(i))
                {
                    raised++;
                }
            }

            float share = raised / (float)inside;
            Assert.InRange(share, 0.15f, 0.5f);
            Assert.InRange(terrain.MaxLevel, 1, levels);
            Assert.True(terrain.Ramps.Count >= 1);
        }
    }

    [Fact]
    public void EveryLevelClusterAndHqCanBeReachedOnRaisedMaps()
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        List<(MapSettings Settings, int Seed)> maps = new();
        foreach (MapSettings shape in _shapes)
        {
            foreach (int levels in new[] { 1, 3 })
            {
                MapSettings settings = shape with { ElevationLevels = levels, ElevationCoverage = 40 };
                for (int seed = 1; seed <= SeedsPerShape; seed++)
                {
                    maps.Add((settings, seed * 6007 + levels));
                }
            }
        }

        string?[] problems = ParallelWork.Run(maps, m =>
        {
            MapGenerationResult result = MapGenerator.Generate(m.Settings, m.Seed, rules);
            string label = $"{m.Settings.Shape} L{m.Settings.ElevationLevels} seed {m.Seed}";
            if (!result.Succeeded)
            {
                return $"{label}: {result.FailureReason}";
            }

            string? problem = FirstReachabilityProblem(result.Map);
            return problem == null ? null : $"{label}: {problem}";
        });

        Assert.Equal(string.Empty, string.Join("\n", problems.Where(p => p != null)));
    }

    [Fact]
    public void CliffsBlockGroundPathsAndRampsJoinAdjacentLevels()
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        MapSettings settings = TestMapSettings.Standard(MapShape.Square, 112, 112) with { ElevationLevels = 2, ElevationCoverage = 45 };
        MapTerrain terrain = MapGenerator.Generate(settings, 777, rules).Map!.Terrain;

        int cliffEdges = 0;
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 0; x + 1 < terrain.CellsX; x++)
            {
                int a = terrain.Index(x, z);
                int b = terrain.Index(x + 1, z);
                if (!terrain.IsWalkable(a) || !terrain.IsWalkable(b) || terrain.IsRamp(a) || terrain.IsRamp(b))
                {
                    continue;
                }

                if (terrain.LevelAt(a) != terrain.LevelAt(b))
                {
                    cliffEdges++;
                    Assert.False(terrain.CanStep(a, b));
                }
                else
                {
                    Assert.True(terrain.CanStep(a, b));
                }
            }
        }

        Assert.True(cliffEdges > 0);
        foreach (MapRamp ramp in terrain.Ramps)
        {
            int bottom = Cell(terrain, ramp.BottomLanding(terrain));
            int top = Cell(terrain, ramp.TopLanding(terrain));
            Assert.Equal(ramp.LowLevel, terrain.LevelAt(bottom));
            Assert.Equal(ramp.LowLevel + 1, terrain.LevelAt(top));

            // The way up the Ramp is about as long as the Ramp, not a detour round the Cliff.
            float climb = GroundDistanceField.From(terrain, bottom).MetersAt(top);
            Assert.True(climb <= rules.RampLength + 4f);
            Assert.Equal(MapTerrain.LevelHeight, terrain.HeightAt(ramp.TopLanding(terrain)) - terrain.HeightAt(ramp.BottomLanding(terrain)), 0.01f);
        }
    }

    [Fact]
    public void HqsStandOnLevelGroundClearOfRamps()
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        Vector2 half = rules.HqFootprint * 0.5f;
        List<(MapSettings Settings, int Seed)> maps = new();
        foreach (MapSettings shape in _shapes)
        {
            for (int seed = 1; seed <= 4; seed++)
            {
                maps.Add((shape with { ElevationLevels = 3, ElevationCoverage = 40 }, seed * 31));
            }
        }

        foreach (MapGenerationResult result in ParallelWork.Run(maps, m => MapGenerator.Generate(m.Settings, m.Seed, rules)))
        {
            Assert.Equal(string.Empty, result.FailureReason);
            GeneratedMap map = result.Map!;
            foreach (Vector3 hq in new[] { map.PlayerHq, map.OrangeHq })
            {
                Assert.True(map.Terrain.IsLevelArea(hq, half.X, half.Y));
                Assert.False(map.Terrain.IsNearRamp(hq, half.X, half.Y, rules.RampBuildClearance));
                Assert.Equal(map.Terrain.HeightAt(hq), hq.Y);
            }
        }
    }

    [Fact]
    public void ObstaclesKeepClearOfRampsAndCrystalCanPreferHighGround()
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        MapSettings settings = TestMapSettings.Standard(MapShape.Square, 128, 128) with
        {
            ElevationLevels = 2,
            ElevationCoverage = 40,
            ObstacleDensity = 60,
            ObstacleBias = 50,
            CrystalPrefersHighGround = true
        };

        // Crystal prefers High ground: a pair may fall back to lower ground, and on the odd Map
        // most of it does, but across several Maps most Crystal sits high.
        int crystal = 0;
        int highCrystal = 0;
        foreach (MapGenerationResult result in ParallelWork.Run(new[] { 1, 2, 3, 4 }, seed => MapGenerator.Generate(settings, seed * 977, rules)))
        {
            GeneratedMap map = result.Map!;
            MapTerrain terrain = map.Terrain;
            Assert.True(map.Obstacles.Count > 0);
            foreach (GeneratedObstacle obstacle in map.Obstacles)
            {
                Assert.False(terrain.IsNearRamp(obstacle.GroundCenter, obstacle.Size.X * 0.5f, obstacle.Size.Z * 0.5f, rules.RampBuildClearance));
                Assert.Equal(terrain.HeightAt(obstacle.GroundCenter), obstacle.GroundCenter.Y);
            }

            // Every Ramp still opens onto ground both HQs reach, and Crystal sits on High ground.
            var fromPlayer = GroundDistanceField.From(terrain, Cell(terrain, map.PlayerHq));
            foreach (MapRamp ramp in terrain.Ramps)
            {
                Assert.True(fromPlayer.IsReachable(Cell(terrain, ramp.BottomLanding(terrain))));
                Assert.True(fromPlayer.IsReachable(Cell(terrain, ramp.TopLanding(terrain))));
            }

            foreach (GeneratedCluster cluster in map.Clusters)
            {
                foreach (Vector3 deposit in cluster.Deposits)
                {
                    Assert.Equal(terrain.HeightAt(deposit), deposit.Y);
                }

                if (cluster.Type != RawResourceType.Crystal)
                {
                    continue;
                }

                crystal++;
                if (terrain.LevelAt(cluster.Deposits[0]) > 0)
                {
                    highCrystal++;
                }
            }

            Assert.Null(FirstReachabilityProblem(map));
        }

        Assert.True(highCrystal * 2 >= crystal);
    }

    [Fact]
    public void ElevationSettingsOutsideTheirLimitsFailWithAReason()
    {
        MapGenerationRules rules = TestMapRules.Shipped();

        MapGenerationResult tooManyLevels = MapGenerator.Generate(TestMapSettings.Default with { ElevationLevels = 4, ElevationCoverage = 20 }, 1, rules);
        MapGenerationResult tooMuchRaised = MapGenerator.Generate(TestMapSettings.Default with { ElevationLevels = 1, ElevationCoverage = 95 }, 1, rules);

        Assert.False(tooManyLevels.Succeeded);
        Assert.NotEmpty(tooManyLevels.FailureReason);
        Assert.False(tooMuchRaised.Succeeded);
        Assert.NotEmpty(tooMuchRaised.FailureReason);
    }

    /// <summary>The first thing wrong with <paramref name="map"/>'s reachability, or null.</summary>
    private static string? FirstReachabilityProblem(GeneratedMap map)
    {
        MapTerrain terrain = map.Terrain;
        var fromPlayer = GroundDistanceField.From(terrain, Cell(terrain, map.PlayerHq));
        if (!fromPlayer.IsReachable(Cell(terrain, map.OrangeHq)))
        {
            return "the HQs aren't joined by ground.";
        }

        for (int i = 0; i < terrain.CellCount; i++)
        {
            if (fromPlayer.HasRoomToStand(i) && !fromPlayer.IsReachable(i))
            {
                return $"level {terrain.LevelAt(i)} ground at cell ({terrain.XOf(i)}, {terrain.ZOf(i)}) can't be reached.";
            }
        }

        foreach (GeneratedCluster cluster in map.Clusters)
        {
            foreach (Vector3 deposit in cluster.Deposits)
            {
                if (!fromPlayer.IsReachable(Cell(terrain, deposit)))
                {
                    return $"a {cluster.Type} Deposit can't be reached.";
                }
            }
        }

        return map.Fairness == null || !map.Fairness.Passed ? "fairness report missing or failed." : null;
    }

    private static int Cell(MapTerrain terrain, Vector3 world)
    {
        terrain.TryWorldToCell(world, out int x, out int z);
        return terrain.Index(x, z);
    }
}
