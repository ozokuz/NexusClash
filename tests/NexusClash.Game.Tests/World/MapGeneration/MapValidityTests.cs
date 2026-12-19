using System;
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
/// Property tests across many Map seeds and every Shape: each Map is valid and fair, its outline
/// follows the Shape, and settings with no valid Map fail cleanly instead of hanging or throwing.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MapValidityTests
{
    private const int SeedsPerShape = 16;

    private static readonly MapSettings[] _shapes =
    {
        TestMapSettings.Standard(MapShape.Square, 96, 96),
        TestMapSettings.Standard(MapShape.Rectangle, 128, 80),
        TestMapSettings.Standard(MapShape.Round, 104, 104),
        TestMapSettings.Standard(MapShape.Hourglass, 96, 128),
        TestMapSettings.Standard(MapShape.Irregular, 112, 96)
    };

    [TestCase]
    public void EveryShapeGivesValidFairMapsAcrossManySeeds()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
        List<string> problems = new();
        foreach (MapSettings settings in _shapes)
        {
            for (int seed = 1; seed <= SeedsPerShape; seed++)
            {
                MapGenerationResult result = MapGenerator.Generate(settings, seed * 7919, rules);
                if (!result.Succeeded)
                {
                    problems.Add($"{settings.Shape} seed {seed * 7919}: {result.FailureReason}");
                    continue;
                }

                CheckMap(result.Map, rules, problems);
            }
        }

        AssertThat(string.Join("\n", problems)).IsEqual(string.Empty);
    }

    [TestCase]
    public void TheOutlineFollowsTheShape()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();

        MapTerrain square = MapGenerator.Generate(TestMapSettings.Standard(MapShape.Square, 80, 120), 5, rules).Map!.Terrain;
        AssertThat(square.Size).IsEqual(new Vector2(80f, 80f));
        AssertThat(square.IsWalkableAt(new Vector3(-39.5f, 0f, -39.5f))).IsTrue();

        MapTerrain rectangle = MapGenerator.Generate(TestMapSettings.Standard(MapShape.Rectangle, 128, 80), 5, rules).Map!.Terrain;
        AssertThat(rectangle.Size).IsEqual(new Vector2(128f, 80f));
        AssertThat(rectangle.IsWalkableAt(new Vector3(63.5f, 0f, 39.5f))).IsTrue();
        AssertThat(rectangle.IsWalkableAt(new Vector3(64.5f, 0f, 0f))).IsFalse();

        MapTerrain round = MapGenerator.Generate(TestMapSettings.Standard(MapShape.Round, 100, 100), 5, rules).Map!.Terrain;
        AssertThat(round.IsWalkableAt(Vector3.Zero)).IsTrue();
        AssertThat(round.IsWalkableAt(new Vector3(0f, 0f, 49f))).IsTrue();
        AssertThat(round.IsWalkableAt(new Vector3(-45f, 0f, -45f))).IsFalse();

        // An Hourglass is pinched across its longer side: its waist is far narrower than its ends.
        MapTerrain hourglass = MapGenerator.Generate(TestMapSettings.Standard(MapShape.Hourglass, 96, 128), 5, rules).Map!.Terrain;
        AssertThat(WalkableAcross(hourglass, 0f)).IsLess(WalkableAcross(hourglass, 60f) / 2);
        AssertThat(hourglass.IsWalkableAt(Vector3.Zero)).IsTrue();
    }

    [TestCase]
    public void SettingsOutsideTheSizeLimitsFailWithAReason()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();

        MapGenerationResult tooSmall = MapGenerator.Generate(TestMapSettings.Standard(MapShape.Square, 8, 8), 1, rules);
        MapGenerationResult tooDeep = MapGenerator.Generate(TestMapSettings.Standard(MapShape.Rectangle, 96, 4000), 1, rules);

        AssertThat(tooSmall.Succeeded).IsFalse();
        AssertThat(tooSmall.FailureReason).IsNotEmpty();
        AssertThat(tooDeep.Succeeded).IsFalse();
        AssertThat(tooDeep.FailureReason).IsNotEmpty();
    }

    [TestCase]
    public void SettingsWithNoValidMapFailAfterTheRetryBudget()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules() with { RetryBudget = 4 };
        MapSettings crowded = TestMapSettings.Standard(MapShape.Square, 48, 48)
        with
        {
            WoodClusters = 400,
            OreClusters = 400
        };

        MapGenerationResult result = MapGenerator.Generate(crowded, 3, rules);

        AssertThat(result.Succeeded).IsFalse();
        AssertThat(result.Map).IsNull();
        AssertThat(result.AttemptsUsed).IsEqual(4);
        AssertThat(result.FailureReason).IsNotEmpty();
    }

    [TestCase]
    public void RulesWithoutTheAuthoredTuningFailCleanly()
    {
        MapGenerationRules shipped = MapRequestFactory.FromDefaultRules();
        MapSettings settings = TestMapSettings.Standard(MapShape.Square, 96, 96);

        // Rules snapshotted from an empty definition, as a caller without match_rules.tres would get.
        MapGenerationRules blank = new MapGenerationDefinition().ToRules();
        MapGenerationResult fromBlank = MapGenerator.Generate(settings, 1, blank);
        MapGenerationResult noShapes = MapGenerator.Generate(settings with { ObstacleDensity = 50 }, 1, shipped with { ObstacleShapes = [] });
        MapGenerationResult noFootprint = MapGenerator.Generate(settings, 1, shipped with { HqFootprint = Vector2.Zero });

        foreach (MapGenerationResult result in new[] { fromBlank, noShapes, noFootprint })
        {
            AssertThat(result.Succeeded).IsFalse();
            AssertThat(result.AttemptsUsed).IsEqual(0);
            AssertThat(result.FailureReason).IsNotEmpty();
        }
    }

    private static void CheckMap(GeneratedMap map, MapGenerationRules rules, List<string> problems)
    {
        string label = $"{map.Settings.Shape} seed {map.Seed}";
        MapTerrain terrain = map.Terrain;
        if (!terrain.TryWorldToCell(map.PlayerHq, out int px, out int pz) || !terrain.TryWorldToCell(map.OrangeHq, out int ox, out int oz))
        {
            problems.Add($"{label}: an HQ is off the Map.");
            return;
        }

        var fromPlayer = GroundDistanceField.From(terrain, terrain.Index(px, pz));
        var fromOrange = GroundDistanceField.From(terrain, terrain.Index(ox, oz));
        float hqDistance = fromPlayer.MetersAt(terrain.Index(ox, oz));
        if (float.IsInfinity(hqDistance) || hqDistance < rules.MinHqGroundDistance)
        {
            problems.Add($"{label}: HQs {hqDistance} m apart by ground.");
        }

        foreach (Vector3 hq in new[] { map.PlayerHq, map.OrangeHq })
        {
            terrain.TryWorldToCell(hq, out int hx, out int hz);
            if (terrain.EdgeDistanceMeters(terrain.Index(hx, hz)) < rules.HqEdgeInset)
            {
                problems.Add($"{label}: an HQ sits closer than {rules.HqEdgeInset} m to the edge.");
            }
        }

        Dictionary<RawResourceType, float> playerNearest = new();
        Dictionary<RawResourceType, float> orangeNearest = new();
        foreach (GeneratedCluster cluster in map.Clusters)
        {
            foreach (Vector3 deposit in cluster.Deposits)
            {
                terrain.TryWorldToCell(deposit, out int dx, out int dz);
                int cell = terrain.Index(dx, dz);
                if (!terrain.IsWalkable(cell) || !fromPlayer.IsReachable(cell) || !fromOrange.IsReachable(cell))
                {
                    problems.Add($"{label}: a {cluster.Type} Deposit can't be reached from both HQs.");
                }

                playerNearest[cluster.Type] = Math.Min(playerNearest.GetValueOrDefault(cluster.Type, float.MaxValue), fromPlayer.MetersAt(cell));
                orangeNearest[cluster.Type] = Math.Min(orangeNearest.GetValueOrDefault(cluster.Type, float.MaxValue), fromOrange.MetersAt(cell));
            }
        }

        foreach (RawResourceType type in new[] { RawResourceType.Wood, RawResourceType.Ore, RawResourceType.Crystal })
        {
            if (!playerNearest.ContainsKey(type))
            {
                problems.Add($"{label}: no {type} Cluster.");
                continue;
            }

            if (Math.Abs(playerNearest[type] - orangeNearest[type]) > rules.NearestGoodTolerance)
            {
                problems.Add($"{label}: nearest {type} {playerNearest[type]} m vs {orangeNearest[type]} m.");
            }
        }

        int playerStarters = CountStarters(map, SideId.Cyan);
        int orangeStarters = CountStarters(map, SideId.Orange);
        int expectedStarters = map.Settings.StarterClustersPerSide * 2;
        if (playerStarters != expectedStarters || orangeStarters != expectedStarters)
        {
            problems.Add($"{label}: Starter Clusters {playerStarters} vs {orangeStarters}, expected {expectedStarters} each.");
        }

        if (map.Fairness == null || !map.Fairness.Passed)
        {
            problems.Add($"{label}: fairness report missing or failed.");
        }
    }

    private static int CountStarters(GeneratedMap map, SideId side)
    {
        int count = 0;
        foreach (GeneratedCluster cluster in map.Clusters)
        {
            if (cluster.Role == ClusterRole.Starter && cluster.Side == side)
            {
                count++;
            }
        }

        return count;
    }

    private static int WalkableAcross(MapTerrain terrain, float z)
    {
        int count = 0;
        for (float x = -terrain.Size.X * 0.5f + 0.5f; x < terrain.Size.X * 0.5f; x += 1f)
        {
            if (terrain.IsWalkableAt(new Vector3(x, 0f, z)))
            {
                count++;
            }
        }

        return count;
    }
}
