using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>
/// Seam tests for rule-based Cluster placement (#104): Starter Cluster guarantees for both sides,
/// exact requested counts, reachability from both HQs, Spread shifting Clusters toward the middle,
/// Crystal High-ground preference (and flat-map ignore), and clean failure on invalid or
/// unplaceable counts.
/// </summary>
public sealed class ClusterPlacementTests
{
    [Fact]
    public void StarterClusterGuaranteeAndExactCountsHoldAcrossManySeeds()
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        MapSettings[] configs =
        {
            TestMapSettings.Default with { Clusters = TestMapSettings.Clusters(wood: 6, ore: 6, crystal: 3), StarterClustersPerSide = 1 },
            TestMapSettings.Default with { Clusters = TestMapSettings.Clusters(wood: 12, ore: 10, crystal: 5), StarterClustersPerSide = 2 },
            TestMapSettings.Standard(MapShape.Round, 112, 112) with { Clusters = TestMapSettings.Clusters(wood: 14, ore: 14, crystal: 6), StarterClustersPerSide = 3 },
            TestMapSettings.Standard(MapShape.Hourglass, 96, 128) with { Clusters = TestMapSettings.Clusters(wood: 8, ore: 8, crystal: 4), StarterClustersPerSide = 0 }
        };

        List<(MapSettings Settings, int Seed)> maps = new();
        foreach (MapSettings settings in configs)
        {
            for (int seed = 1; seed <= 10; seed++)
            {
                maps.Add((settings, seed));
            }
        }

        MapGenerationResult[] results = ParallelWork.Run(maps, m => MapGenerator.Generate(m.Settings, m.Seed * 3571, rules));
        List<string> problems = new();
        for (int i = 0; i < maps.Count; i++)
        {
            (MapSettings settings, int seed) = maps[i];
            MapGenerationResult result = results[i];
            if (!result.Succeeded)
            {
                problems.Add($"{settings.Shape} starters={settings.StarterClustersPerSide} seed={seed}: {result.FailureReason}");
                continue;
            }

            GeneratedMap map = result.Map!;
            VerifyCountsAndStarters(map, rules, problems);
        }

        Assert.Equal(string.Empty, string.Join("\n", problems));
    }

    [Fact]
    public void HigherSpreadMovesNonStarterClustersTowardTheContestedMiddle()
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        MapSettings towardHqs = TestMapSettings.Default with
        {
            Clusters = TestMapSettings.Clusters(wood: 12, ore: 12, crystal: 6),
            StarterClustersPerSide = 1,
            ClusterSpread = 0f
        };
        MapSettings contested = towardHqs with { ClusterSpread = 1f };

        double lowNearDistanceSum = 0.0;
        double highNearDistanceSum = 0.0;
        double lowAsymmetrySum = 0.0;
        double highAsymmetrySum = 0.0;
        int seeds = 12;

        int[] seedList = Enumerable.Range(1, seeds).ToArray();
        MapGenerationResult[] lowResults = ParallelWork.Run(seedList, seed => MapGenerator.Generate(towardHqs, seed * 1009, rules));
        MapGenerationResult[] highResults = ParallelWork.Run(seedList, seed => MapGenerator.Generate(contested, seed * 1009, rules));
        foreach (int seed in seedList)
        {
            MapGenerationResult lowResult = lowResults[seed - 1];
            MapGenerationResult highResult = highResults[seed - 1];

            Assert.True(lowResult.Succeeded, $"low {seed}: {lowResult.FailureReason}");
            Assert.True(highResult.Succeeded, $"high {seed}: {highResult.FailureReason}");

            (double lowNear, double lowAsym) = MeasureNonStarterSpread(lowResult.Map!);
            (double highNear, double highAsym) = MeasureNonStarterSpread(highResult.Map!);
            lowNearDistanceSum += lowNear;
            highNearDistanceSum += highNear;
            lowAsymmetrySum += lowAsym;
            highAsymmetrySum += highAsym;
        }

        double meanLowNear = lowNearDistanceSum / seeds;
        double meanHighNear = highNearDistanceSum / seeds;
        double meanLowAsym = lowAsymmetrySum / seeds;
        double meanHighAsym = highAsymmetrySum / seeds;

        Assert.True(meanHighNear > meanLowNear + 10.0);
        Assert.True(meanHighAsym < meanLowAsym - 15.0);
    }

    [Fact]
    public void CrystalHighGroundPreferenceIsIgnoredOnFlatMaps()
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        MapSettings off = TestMapSettings.Default with { PreferHighGround = false };
        MapSettings on = TestMapSettings.Default with { PreferHighGround = true };

        MapGenerationResult offResult = MapGenerator.Generate(off, 777, rules);
        MapGenerationResult onResult = MapGenerator.Generate(on, 777, rules);

        Assert.True(offResult.Succeeded);
        Assert.True(onResult.Succeeded);
        Assert.Equal(offResult.Map!.Clusters.Count, onResult.Map!.Clusters.Count);

        for (int i = 0; i < offResult.Map.Clusters.Count; i++)
        {
            GeneratedCluster a = offResult.Map.Clusters[i];
            GeneratedCluster b = onResult.Map.Clusters[i];
            Assert.Equal(a.Good, b.Good);
            Assert.Equal(a.Role, b.Role);
            Assert.Equal(a.Side, b.Side);
            Assert.Equal(a.Deposits.Count, b.Deposits.Count);
            for (int d = 0; d < a.Deposits.Count; d++)
            {
                Assert.Equal(a.Deposits[d], b.Deposits[d]);
            }
        }
    }

    [Fact]
    public void PreferHighGroundPlacesCrystalOnRaisedCellsWhenAvailable()
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        MapSettings settings = TestMapSettings.Standard(MapShape.Square, 96, 96)
        with
        {
            Clusters = TestMapSettings.Clusters(wood: 4, ore: 4, crystal: 4),
            StarterClustersPerSide = 1,
            ClusterSpread = 0.8f,
            PreferHighGround = true
        };

        var terrain = MapTerrain.CreateFlat(96, 96);
        MapDraft draft = new(settings, rules, terrain);
        MapRandom random = new(42);
        Assert.True(HqPlacement.TryPlace(draft, random, out _));

        // Mark a generous central plateau as High ground (elevation 1).
        draft.CellElevationProvider = cell =>
        {
            Vector3 center = terrain.CellCenter(cell);
            return Math.Abs(center.X) <= 22f && Math.Abs(center.Z) <= 22f ? 1 : 0;
        };

        bool placed = ClusterPlacement.TryPlace(draft, random, out MapFailure failure);
        Assert.True(placed);
        Assert.Equal(MapFailure.None, failure);

        int crystalClusters = 0;
        foreach (GeneratedCluster cluster in draft.Clusters)
        {
            if (cluster.Good != ShippedGoods.Crystal)
            {
                continue;
            }

            crystalClusters++;
            foreach (Vector3 deposit in cluster.Deposits)
            {
                Assert.True(terrain.TryWorldToCell(deposit, out int x, out int z));
                Assert.Equal(1, draft.CellElevation(terrain.Index(x, z)));
            }
        }

        Assert.Equal(4, crystalClusters);
    }

    [Fact]
    public void PreferHighGroundFallsBackToLowerGroundWhenHighGroundIsFull()
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        MapSettings settings = TestMapSettings.Standard(MapShape.Square, 96, 96)
        with
        {
            Clusters = TestMapSettings.Clusters(wood: 4, ore: 4, crystal: 6),
            StarterClustersPerSide = 1,
            PreferHighGround = true
        };

        var terrain = MapTerrain.CreateFlat(96, 96);
        MapDraft draft = new(settings, rules, terrain);
        MapRandom random = new(99);
        Assert.True(HqPlacement.TryPlace(draft, random, out _));

        // Only a tiny central patch is High ground: not enough for 6 spaced Crystal Clusters.
        draft.CellElevationProvider = cell =>
        {
            Vector3 center = terrain.CellCenter(cell);
            return Math.Abs(center.X) <= 5f && Math.Abs(center.Z) <= 5f ? 1 : 0;
        };

        bool placed = ClusterPlacement.TryPlace(draft, random, out MapFailure failure);
        Assert.True(placed);
        Assert.Equal(MapFailure.None, failure);

        int crystalClusters = 0;
        foreach (GeneratedCluster cluster in draft.Clusters)
        {
            if (cluster.Good == ShippedGoods.Crystal)
            {
                crystalClusters++;
            }
        }

        Assert.Equal(6, crystalClusters);
    }

    [Fact]
    public void InvalidCountsAndSpreadFailCleanlyBeforeRetrying()
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        MapSettings[] invalid =
        {
            TestMapSettings.Default with { Clusters = TestMapSettings.Clusters(wood: 3), StarterClustersPerSide = 2 },
            TestMapSettings.Default with { Clusters = TestMapSettings.Clusters(ore: 2), StarterClustersPerSide = 2 },
            TestMapSettings.Default with { Clusters = TestMapSettings.Clusters(wood: -1), StarterClustersPerSide = 0 },
            TestMapSettings.Default with { Clusters = TestMapSettings.Clusters(ore: -1), StarterClustersPerSide = 0 },
            TestMapSettings.Default with { Clusters = TestMapSettings.Clusters(crystal: -1) },
            TestMapSettings.Default with { StarterClustersPerSide = -1 },
            TestMapSettings.Default with { ClusterSpread = -0.1f },
            TestMapSettings.Default with { ClusterSpread = 1.1f },
            TestMapSettings.Default with { ClusterSpread = float.NaN }
        };

        foreach (MapSettings settings in invalid)
        {
            MapGenerationResult result = MapGenerator.Generate(settings, 1, rules);
            Assert.False(result.Succeeded);
            Assert.Null(result.Map);
            Assert.Equal(0, result.AttemptsUsed);
            Assert.NotEmpty(result.FailureReason);
        }
    }

    [Fact]
    public void UnplaceableStarterOrClusterCountsFailCleanlyInsteadOfPlacingFewer()
    {
        MapGenerationRules rules = TestMapRules.Shipped() with { RetryBudget = 4 };
        MapSettings tooManyStarters = TestMapSettings.Standard(MapShape.Square, 48, 48)
        with
        {
            Clusters = TestMapSettings.Clusters(wood: 20, ore: 20, crystal: 0),
            StarterClustersPerSide = 10
        };
        MapSettings tooManyCrystals = TestMapSettings.Standard(MapShape.Square, 48, 48)
        with
        {
            Clusters = TestMapSettings.Clusters(wood: 2, ore: 2, crystal: 120),
            StarterClustersPerSide = 1
        };

        foreach (MapSettings settings in new[] { tooManyStarters, tooManyCrystals })
        {
            MapGenerationResult result = MapGenerator.Generate(settings, 5, rules);
            Assert.False(result.Succeeded);
            Assert.Null(result.Map);
            Assert.Equal(4, result.AttemptsUsed);
            Assert.NotEmpty(result.FailureReason);
        }
    }

    private static void VerifyCountsAndStarters(GeneratedMap map, MapGenerationRules rules, List<string> problems)
    {
        string label = $"{map.Settings.Shape} seed={map.Seed}";
        MapTerrain terrain = map.Terrain;
        terrain.TryWorldToCell(map.PlayerHq, out int px, out int pz);
        terrain.TryWorldToCell(map.OrangeHq, out int ox, out int oz);
        var fromPlayer = GroundDistanceField.From(terrain, terrain.Index(px, pz));
        var fromOrange = GroundDistanceField.From(terrain, terrain.Index(ox, oz));

        int totalWood = 0;
        int totalOre = 0;
        int totalCrystal = 0;
        int playerStarterWood = 0;
        int playerStarterOre = 0;
        int orangeStarterWood = 0;
        int orangeStarterOre = 0;

        foreach (GeneratedCluster cluster in map.Clusters)
        {
            if (cluster.Good == ShippedGoods.Wood)
            {
                totalWood++;
            }
            else if (cluster.Good == ShippedGoods.Ore)
            {
                totalOre++;
            }
            else
            {
                totalCrystal++;
            }

            if (cluster.Role == ClusterRole.Starter)
            {
                if (cluster.Side == SideId.Cyan && cluster.Good == ShippedGoods.Wood)
                {
                    playerStarterWood++;
                }
                else if (cluster.Side == SideId.Cyan && cluster.Good == ShippedGoods.Ore)
                {
                    playerStarterOre++;
                }
                else if (cluster.Side == SideId.Orange && cluster.Good == ShippedGoods.Wood)
                {
                    orangeStarterWood++;
                }
                else if (cluster.Side == SideId.Orange && cluster.Good == ShippedGoods.Ore)
                {
                    orangeStarterOre++;
                }
            }

            float nearestOwn = float.PositiveInfinity;
            foreach (Vector3 deposit in cluster.Deposits)
            {
                if (!terrain.TryWorldToCell(deposit, out int dx, out int dz))
                {
                    problems.Add($"{label}: Deposit off the Map.");
                    continue;
                }

                int cell = terrain.Index(dx, dz);
                if (!fromPlayer.IsReachable(cell) || !fromOrange.IsReachable(cell))
                {
                    problems.Add($"{label}: {cluster.Good} Deposit not reachable from both HQs.");
                }

                if (cluster.Role == ClusterRole.Starter && cluster.Side.HasValue)
                {
                    GroundDistanceField own = cluster.Side.Value == SideId.Cyan ? fromPlayer : fromOrange;
                    nearestOwn = Math.Min(nearestOwn, own.MetersAt(cell));
                }
            }

            if (cluster.Role == ClusterRole.Starter && nearestOwn > rules.StarterClusterMaxDistance + 2f)
            {
                problems.Add($"{label}: Starter {cluster.Good} for {cluster.Side} too far ({nearestOwn:0.0} m).");
            }
        }

        if (totalWood != map.Settings.ClustersOf(ShippedGoods.Wood) || totalOre != map.Settings.ClustersOf(ShippedGoods.Ore) || totalCrystal != map.Settings.ClustersOf(ShippedGoods.Crystal))
        {
            problems.Add($"{label}: totals W={totalWood} O={totalOre} C={totalCrystal} != expected W={map.Settings.ClustersOf(ShippedGoods.Wood)} O={map.Settings.ClustersOf(ShippedGoods.Ore)} C={map.Settings.ClustersOf(ShippedGoods.Crystal)}.");
        }

        int expected = map.Settings.StarterClustersPerSide;
        if (playerStarterWood != expected || playerStarterOre != expected
            || orangeStarterWood != expected || orangeStarterOre != expected)
        {
            problems.Add($"{label}: Starter counts P(W={playerStarterWood},O={playerStarterOre}) O(W={orangeStarterWood},O={orangeStarterOre}) != {expected}.");
        }
    }

    private static (double MeanNearHqDistance, double MeanAsymmetry) MeasureNonStarterSpread(GeneratedMap map)
    {
        MapTerrain terrain = map.Terrain;
        terrain.TryWorldToCell(map.PlayerHq, out int px, out int pz);
        terrain.TryWorldToCell(map.OrangeHq, out int ox, out int oz);
        var fromPlayer = GroundDistanceField.From(terrain, terrain.Index(px, pz));
        var fromOrange = GroundDistanceField.From(terrain, terrain.Index(ox, oz));

        double nearSum = 0.0;
        double asymSum = 0.0;
        int count = 0;
        foreach (GeneratedCluster cluster in map.Clusters)
        {
            if (cluster.Role != ClusterRole.Contested)
            {
                continue;
            }

            foreach (Vector3 deposit in cluster.Deposits)
            {
                terrain.TryWorldToCell(deposit, out int dx, out int dz);
                int cell = terrain.Index(dx, dz);
                double dPlayer = fromPlayer.MetersAt(cell);
                double dOrange = fromOrange.MetersAt(cell);
                nearSum += Math.Min(dPlayer, dOrange);
                asymSum += Math.Abs(dPlayer - dOrange);
                count++;
            }
        }

        return count == 0 ? (0.0, 0.0) : (nearSum / count, asymSum / count);
    }
}
