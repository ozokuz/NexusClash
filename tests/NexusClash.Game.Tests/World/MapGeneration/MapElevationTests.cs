using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Systems.Goods;
using NexusClash.World.MapGeneration;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.MapGeneration;

/// <summary>
/// Seam tests for Elevation levels, Cliffs and Ramps in <see cref="MapGenerator"/> (#106): Flat
/// keeps the old Map; raised Maps cover about the chosen share in up to the chosen number of
/// levels; Cliffs block ground paths and Ramps join adjacent levels, so every level, Cluster and HQ
/// can be reached; HQs stand on level ground clear of Ramps.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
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

    [TestCase]
    public void FlatOrZeroCoverageGivesTheSameMapAsBefore()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
        GeneratedMap before = MapGenerator.Generate(MatchSettings.Default.Map, 9001, rules).Map!;

        foreach (MapSettings flat in new[]
        {
            MatchSettings.Default.Map with { ElevationLevels = 3, ElevationCoverage = 0 },
            MatchSettings.Default.Map with { ElevationLevels = 0, ElevationCoverage = 40 }
        })
        {
            GeneratedMap map = MapGenerator.Generate(flat, 9001, rules).Map!;

            AssertThat(map.PlayerHq).IsEqual(before.PlayerHq);
            AssertThat(map.OrangeHq).IsEqual(before.OrangeHq);
            AssertThat(map.Clusters.Count).IsEqual(before.Clusters.Count);
            for (int c = 0; c < map.Clusters.Count; c++)
            {
                AssertThat(map.Clusters[c].Deposits).IsEqual(before.Clusters[c].Deposits);
            }

            AssertThat(map.Terrain.Ramps.Count).IsEqual(0);
            AssertThat(map.Terrain.MaxLevel).IsEqual(0);
            AssertThat(map.Terrain.HeightAt(map.PlayerHq)).IsEqual(0f);
        }
    }

    [TestCase]
    public void RaisedMapsCoverAboutTheChosenShareInUpToTheChosenLevels()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
        foreach (int levels in new[] { 1, 2, 3 })
        {
            MapSettings settings = TestMapSettings.Standard(MapShape.Square, 128, 128) with { ElevationLevels = levels, ElevationCoverage = 35 };
            MapTerrain terrain = MapGenerator.Generate(settings, 4100 + levels, rules).Map!.Terrain;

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
            AssertThat(share).IsBetween(0.15f, 0.5f);
            AssertThat(terrain.MaxLevel).IsBetween(1, levels);
            AssertThat(terrain.Ramps.Count).IsGreaterEqual(1);
        }
    }

    [TestCase]
    public void EveryLevelClusterAndHqCanBeReachedOnRaisedMaps()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
        List<string> problems = new();
        foreach (MapSettings shape in _shapes)
        {
            foreach (int levels in new[] { 1, 3 })
            {
                MapSettings settings = shape with { ElevationLevels = levels, ElevationCoverage = 40 };
                for (int seed = 1; seed <= SeedsPerShape; seed++)
                {
                    MapGenerationResult result = MapGenerator.Generate(settings, seed * 6007 + levels, rules);
                    string label = $"{settings.Shape} L{levels} seed {seed * 6007 + levels}";
                    if (!result.Succeeded)
                    {
                        problems.Add($"{label}: {result.FailureReason}");
                        continue;
                    }

                    string? problem = FirstReachabilityProblem(result.Map);
                    if (problem != null)
                    {
                        problems.Add($"{label}: {problem}");
                    }
                }
            }
        }

        AssertThat(string.Join("\n", problems)).IsEqual(string.Empty);
    }

    [TestCase]
    public void CliffsBlockGroundPathsAndRampsJoinAdjacentLevels()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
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
                    AssertThat(terrain.CanStep(a, b)).IsFalse();
                }
                else
                {
                    AssertThat(terrain.CanStep(a, b)).IsTrue();
                }
            }
        }

        AssertThat(cliffEdges).IsGreater(0);
        foreach (MapRamp ramp in terrain.Ramps)
        {
            int bottom = Cell(terrain, ramp.BottomLanding(terrain));
            int top = Cell(terrain, ramp.TopLanding(terrain));
            AssertThat(terrain.LevelAt(bottom)).IsEqual(ramp.LowLevel);
            AssertThat(terrain.LevelAt(top)).IsEqual(ramp.LowLevel + 1);

            // The way up the Ramp is about as long as the Ramp, not a detour round the Cliff.
            float climb = GroundDistanceField.From(terrain, bottom).MetersAt(top);
            AssertThat(climb).IsLessEqual(rules.RampLength + 4f);
            AssertThat(terrain.HeightAt(ramp.TopLanding(terrain)) - terrain.HeightAt(ramp.BottomLanding(terrain)))
                .IsEqualApprox(MapTerrain.LevelHeight, 0.01f);
        }
    }

    [TestCase]
    public void HqsStandOnLevelGroundClearOfRamps()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
        Vector2 half = rules.HqFootprint * 0.5f;
        foreach (MapSettings shape in _shapes)
        {
            MapSettings settings = shape with { ElevationLevels = 3, ElevationCoverage = 40 };
            for (int seed = 1; seed <= 4; seed++)
            {
                MapGenerationResult result = MapGenerator.Generate(settings, seed * 31, rules);
                AssertThat(result.FailureReason).IsEqual(string.Empty);
                GeneratedMap map = result.Map!;
                foreach (Vector3 hq in new[] { map.PlayerHq, map.OrangeHq })
                {
                    AssertThat(map.Terrain.IsLevelArea(hq, half.X, half.Y)).IsTrue();
                    AssertThat(map.Terrain.IsNearRamp(hq, half.X, half.Y, rules.RampBuildClearance)).IsFalse();
                    AssertThat(hq.Y).IsEqual(map.Terrain.HeightAt(hq));
                }
            }
        }
    }

    [TestCase]
    public void ObstaclesKeepClearOfRampsAndCrystalCanPreferHighGround()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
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
        for (int seed = 1; seed <= 4; seed++)
        {
            GeneratedMap map = MapGenerator.Generate(settings, seed * 977, rules).Map!;
            MapTerrain terrain = map.Terrain;
            AssertThat(map.Obstacles.Count).IsGreater(0);
            foreach (GeneratedObstacle obstacle in map.Obstacles)
            {
                AssertThat(terrain.IsNearRamp(obstacle.GroundCenter, obstacle.Size.X * 0.5f, obstacle.Size.Z * 0.5f, rules.RampBuildClearance)).IsFalse();
                AssertThat(obstacle.GroundCenter.Y).IsEqual(terrain.HeightAt(obstacle.GroundCenter));
            }

            // Every Ramp still opens onto ground both HQs reach, and Crystal sits on High ground.
            var fromPlayer = GroundDistanceField.From(terrain, Cell(terrain, map.PlayerHq));
            foreach (MapRamp ramp in terrain.Ramps)
            {
                AssertThat(fromPlayer.IsReachable(Cell(terrain, ramp.BottomLanding(terrain)))).IsTrue();
                AssertThat(fromPlayer.IsReachable(Cell(terrain, ramp.TopLanding(terrain)))).IsTrue();
            }

            foreach (GeneratedCluster cluster in map.Clusters)
            {
                foreach (Vector3 deposit in cluster.Deposits)
                {
                    AssertThat(deposit.Y).IsEqual(terrain.HeightAt(deposit));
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

            AssertThat(FirstReachabilityProblem(map)).IsNull();
        }

        AssertThat(highCrystal * 2).IsGreaterEqual(crystal);
    }

    [TestCase]
    public void ElevationSettingsOutsideTheirLimitsFailWithAReason()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();

        MapGenerationResult tooManyLevels = MapGenerator.Generate(MatchSettings.Default.Map with { ElevationLevels = 4, ElevationCoverage = 20 }, 1, rules);
        MapGenerationResult tooMuchRaised = MapGenerator.Generate(MatchSettings.Default.Map with { ElevationLevels = 1, ElevationCoverage = 95 }, 1, rules);

        AssertThat(tooManyLevels.Succeeded).IsFalse();
        AssertThat(tooManyLevels.FailureReason).IsNotEmpty();
        AssertThat(tooMuchRaised.Succeeded).IsFalse();
        AssertThat(tooMuchRaised.FailureReason).IsNotEmpty();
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
