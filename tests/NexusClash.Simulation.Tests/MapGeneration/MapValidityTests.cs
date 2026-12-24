using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>
/// Property tests across many Map seeds and every Shape: each Map is valid and fair, its outline
/// follows the Shape, and settings with no valid Map fail cleanly instead of hanging or throwing.
/// </summary>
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

    [Fact]
    public void EveryShapeGivesValidFairMapsAcrossManySeeds()
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        List<(MapSettings Settings, int Seed)> maps = new();
        foreach (MapSettings settings in _shapes)
        {
            for (int seed = 1; seed <= SeedsPerShape; seed++)
            {
                maps.Add((settings, seed * 7919));
            }
        }

        MapGenerationResult[] results = ParallelWork.Run(maps, m => MapGenerator.Generate(m.Settings, m.Seed, rules));
        List<string> problems = new();
        for (int i = 0; i < maps.Count; i++)
        {
            MapGenerationResult result = results[i];
            if (!result.Succeeded)
            {
                problems.Add($"{maps[i].Settings.Shape} seed {maps[i].Seed}: {result.FailureReason}");
                continue;
            }

            CheckMap(result.Map, rules, problems);
        }

        Assert.Equal(string.Empty, string.Join("\n", problems));
    }

    [Fact]
    public void TheOutlineFollowsTheShape()
    {
        MapGenerationRules rules = TestMapRules.Shipped();

        MapTerrain square = MapGenerator.Generate(TestMapSettings.Standard(MapShape.Square, 80, 120), 5, rules).Map!.Terrain;
        Assert.Equal(new Vector2(80f, 80f), square.Size);
        Assert.True(square.IsWalkableAt(new Vector3(-39.5f, 0f, -39.5f)));

        MapTerrain rectangle = MapGenerator.Generate(TestMapSettings.Standard(MapShape.Rectangle, 128, 80), 5, rules).Map!.Terrain;
        Assert.Equal(new Vector2(128f, 80f), rectangle.Size);
        Assert.True(rectangle.IsWalkableAt(new Vector3(63.5f, 0f, 39.5f)));
        Assert.False(rectangle.IsWalkableAt(new Vector3(64.5f, 0f, 0f)));

        MapTerrain round = MapGenerator.Generate(TestMapSettings.Standard(MapShape.Round, 100, 100), 5, rules).Map!.Terrain;
        Assert.True(round.IsWalkableAt(Vector3.Zero));
        Assert.True(round.IsWalkableAt(new Vector3(0f, 0f, 49f)));
        Assert.False(round.IsWalkableAt(new Vector3(-45f, 0f, -45f)));

        // An Hourglass is pinched across its longer side: its waist is at most a little over half its ends.
        MapTerrain hourglass = MapGenerator.Generate(TestMapSettings.Standard(MapShape.Hourglass, 96, 128), 5, rules).Map!.Terrain;
        Assert.True(WalkableAcross(hourglass, 0f) < WalkableAcross(hourglass, 60f) * 2 / 3);
        Assert.True(hourglass.IsWalkableAt(Vector3.Zero));
    }

    [Fact]
    public void EverySeedGivesAStandardHourglassAtItsSmallestSize()
    {
        // A narrower waist left a 96 m Hourglass too little ground for the Standard Clusters: about
        // 1 seed in 12 failed every try (#28).
        MapGenerationRules rules = TestMapRules.Shipped();
        MapSettings settings = TestMapSettings.Standard(MapShape.Hourglass, 96, 96);
        int[] seeds = Enumerable.Range(1, 60).ToArray();
        bool[] succeeded = ParallelWork.Run(seeds, seed => MapGenerator.Generate(settings, seed, rules).Succeeded);
        List<int> failed = new();
        for (int i = 0; i < seeds.Length; i++)
        {
            if (!succeeded[i])
            {
                failed.Add(seeds[i]);
            }
        }

        Assert.Empty(failed);
    }

    [Fact]
    public void SettingsOutsideTheSizeLimitsFailWithAReason()
    {
        MapGenerationRules rules = TestMapRules.Shipped();

        MapGenerationResult tooSmall = MapGenerator.Generate(TestMapSettings.Standard(MapShape.Square, 8, 8), 1, rules);
        MapGenerationResult tooDeep = MapGenerator.Generate(TestMapSettings.Standard(MapShape.Rectangle, 96, 4000), 1, rules);

        Assert.False(tooSmall.Succeeded);
        Assert.NotEmpty(tooSmall.FailureReason);
        Assert.False(tooDeep.Succeeded);
        Assert.NotEmpty(tooDeep.FailureReason);
    }

    [Fact]
    public void SettingsWithNoValidMapFailAfterTheRetryBudget()
    {
        MapGenerationRules rules = TestMapRules.Shipped() with { RetryBudget = 4 };
        MapSettings crowded = TestMapSettings.Standard(MapShape.Square, 48, 48)
        with
        {
            Clusters = TestMapSettings.Clusters(wood: 400, ore: 400)
        };

        MapGenerationResult result = MapGenerator.Generate(crowded, 3, rules);

        Assert.False(result.Succeeded);
        Assert.Null(result.Map);
        Assert.Equal(4, result.AttemptsUsed);
        Assert.NotEmpty(result.FailureReason);
    }

    [Fact]
    public void RulesWithoutTheAuthoredTuningFailCleanly()
    {
        MapGenerationRules shipped = TestMapRules.Shipped();
        MapSettings settings = TestMapSettings.Standard(MapShape.Square, 96, 96);

        // Rules with every value zero, as a caller without match_rules.tres would get.
        MapGenerationRules blank = TestMapRules.Blank();
        MapGenerationResult fromBlank = MapGenerator.Generate(settings, 1, blank);
        MapGenerationResult noShapes = MapGenerator.Generate(settings with { ObstacleDensity = 50 }, 1, shipped with { ObstacleShapes = [] });
        MapGenerationResult noFootprint = MapGenerator.Generate(settings, 1, shipped with { HqFootprint = Vector2.Zero });

        foreach (MapGenerationResult result in new[] { fromBlank, noShapes, noFootprint })
        {
            Assert.False(result.Succeeded);
            Assert.Equal(0, result.AttemptsUsed);
            Assert.NotEmpty(result.FailureReason);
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

        Dictionary<DefinitionId, float> playerNearest = new();
        Dictionary<DefinitionId, float> orangeNearest = new();
        foreach (GeneratedCluster cluster in map.Clusters)
        {
            foreach (Vector3 deposit in cluster.Deposits)
            {
                terrain.TryWorldToCell(deposit, out int dx, out int dz);
                int cell = terrain.Index(dx, dz);
                if (!terrain.IsWalkable(cell) || !fromPlayer.IsReachable(cell) || !fromOrange.IsReachable(cell))
                {
                    problems.Add($"{label}: a {cluster.Good} Deposit can't be reached from both HQs.");
                }

                playerNearest[cluster.Good] = Math.Min(playerNearest.GetValueOrDefault(cluster.Good, float.MaxValue), fromPlayer.MetersAt(cell));
                orangeNearest[cluster.Good] = Math.Min(orangeNearest.GetValueOrDefault(cluster.Good, float.MaxValue), fromOrange.MetersAt(cell));
            }
        }

        foreach (DefinitionId type in new[] { ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal })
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
