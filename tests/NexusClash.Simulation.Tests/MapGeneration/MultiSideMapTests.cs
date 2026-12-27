using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>
/// Maps for three and four Sides (FFA-3, FFA-4 and 2v2) on every Shape: one HQ per Side, each
/// Side's Starter Clusters, fairness across every Side, allies side by side in 2v2, and the same
/// Map for the same seed and settings.
/// </summary>
public sealed class MultiSideMapTests
{
    private const int SeedsPerShape = 3;

    // The smallest Maps Match setup allows four Sides on (MinFourSideMapSide in match_rules.tres).
    private static readonly MapSettings[] _shapes =
    {
        TestMapSettings.Standard(MapShape.Square, 112, 112),
        TestMapSettings.Standard(MapShape.Rectangle, 144, 112),
        TestMapSettings.Standard(MapShape.Round, 112, 112),
        TestMapSettings.Standard(MapShape.Hourglass, 112, 144),
        TestMapSettings.Standard(MapShape.Irregular, 112, 112)
    };

    [Fact]
    public void ThreeSidesGiveValidFairMapsOnEveryShape() => CheckEveryShape(MatchFormat.FreeForAllThree);

    [Fact]
    public void FourSidesInFreeForAllGiveValidFairMapsOnEveryShape() => CheckEveryShape(MatchFormat.FreeForAllFour);

    [Fact]
    public void FourSidesInTwoVsTwoGiveValidFairMapsOnEveryShape() => CheckEveryShape(MatchFormat.TwoVsTwo);

    [Fact]
    public void InTwoVsTwoEachSideHasItsAllyNearerThanAnyEnemy()
    {
        MapGenerationRules rules = Rules(MatchFormat.TwoVsTwo);
        List<string> problems = new();
        foreach ((MapSettings settings, int seed, MapGenerationResult result) in GenerateEveryShape(104729, rules))
        {
            if (!result.Succeeded)
            {
                problems.Add($"{settings.Shape} seed {seed}: {result.FailureReason}");
                continue;
            }

            GeneratedMap map = result.Map;
            foreach (SideId side in MatchFormats.Sides(MatchFormat.TwoVsTwo))
            {
                GroundDistanceField field = FieldFrom(map, map.GetHqPosition(side));
                float ally = float.PositiveInfinity;
                float enemy = float.PositiveInfinity;
                foreach (SideId other in MatchFormats.Sides(MatchFormat.TwoVsTwo))
                {
                    if (other == side)
                    {
                        continue;
                    }

                    float meters = field.MetersAt(CellOf(map, map.GetHqPosition(other)));
                    if (MatchFormats.AreAllies(MatchFormat.TwoVsTwo, side, other))
                    {
                        ally = Math.Min(ally, meters);
                    }
                    else
                    {
                        enemy = Math.Min(enemy, meters);
                    }
                }

                if (ally >= enemy)
                {
                    problems.Add($"{settings.Shape} seed {map.Seed}: {side}'s ally is {ally} m away, its nearest enemy {enemy} m.");
                }
            }
        }

        Assert.Equal(string.Empty, string.Join("\n", problems));
    }

    [Fact]
    public void TheSameSeedAndSettingsGiveTheSameFourSideMap()
    {
        MapGenerationRules rules = Rules(MatchFormat.TwoVsTwo);
        MapSettings settings = TestMapSettings.Standard(MapShape.Irregular, 112, 112);

        MapGenerationResult first = MapGenerator.Generate(settings, 777, rules);
        MapGenerationResult second = MapGenerator.Generate(settings, 777, rules);

        Assert.True(first.Succeeded);
        Assert.Equal(first.Map!.Fingerprint, second.Map!.Fingerprint);
    }

    [Fact]
    public void AMapTooSmallForFourHqsFailsWithTheReason()
    {
        MapGenerationRules rules = Rules(MatchFormat.FreeForAllFour);
        MapSettings small = TestMapSettings.Standard(MapShape.Square, 88, 88);

        MapGenerationResult result = MapGenerator.Generate(small, 1, rules);

        Assert.False(result.Succeeded);
        Assert.Equal(0, result.AttemptsUsed);
        Assert.Equal("Too small for four HQs: a Square Map needs Width and Depth of at least 96 m.", result.FailureReason);
        Assert.Equal(result.FailureReason, rules.SizeProblem(small));
        Assert.Equal(string.Empty, Rules(MatchFormat.FreeForAllThree).SizeProblem(small));
    }

    [Fact]
    public void HourglassAndIrregularMapsNeedMoreRoomForFourHqs()
    {
        MapGenerationRules rules = Rules(MatchFormat.TwoVsTwo);

        Assert.Equal(string.Empty, rules.SizeProblem(TestMapSettings.Standard(MapShape.Round, 96, 96)));
        Assert.Contains("Hourglass", rules.SizeProblem(TestMapSettings.Standard(MapShape.Hourglass, 96, 128)));
        Assert.Equal(string.Empty, rules.SizeProblem(TestMapSettings.Standard(MapShape.Irregular, 104, 104)));
    }

    /// <summary>Every Side has as much ground as with two, and an HQ stands no nearer to its rivals; the settings stay as they were chosen, as everybody's screen shows them.</summary>
    [Fact]
    public void AMapGetsLargerForMoreSidesWhereTheModeSaysSo()
    {
        MapGenerationRules rules = Rules(MatchFormat.FreeForAllFour) with { GroundPerMoreSidePercent = 50 };
        MapSettings chosen = TestMapSettings.Default;

        GeneratedMap map = MapGenerator.Generate(chosen, 777, rules).Map!;

        Assert.Equal((136, 136, chosen), (map.Terrain.CellsX, map.Terrain.CellsZ, map.Settings));
        Assert.Equal(chosen, (rules with { Format = MatchFormat.OneVsOne }).Grown(chosen));
        Assert.Equal(rules.MaxMapSide, rules.Grown(TestMapSettings.Standard(MapShape.Square, 160, 160)).Width);
    }

    /// <summary>Host and Guest make the same Map, however many cores each has and whichever try is ready first: Maps that took several tries are the same made one try at a time, and with other Maps in the way.</summary>
    [Fact]
    public void HowManyTriesAreMadeAtOnceChangesNoMap()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        DefinitionId mode = new("long_combined");
        MapGenerationRules rules = shipped.ModeOrDefault(mode).ApplyTo(shipped.Environments[0].PlayedIn(mode).ApplyTo(TestMapRules.Shipped())) with { Format = MatchFormat.FreeForAllFour };
        MapSettings settings = shipped.Environments[0].Fit(TestMapSettings.Default, mode);

        (string Fingerprint, int Tries)[][] made = ParallelWork.Run<int, (string, int)[]>([3, 5, 7, 8], seed => [.. new[] { 1, 3, 4 }.Select(atOnce =>
        {
            MapGenerationResult result = MapGenerator.Generate(settings, seed, rules, atOnce);
            return (result.Map!.Fingerprint, result.AttemptsUsed);
        })]);

        Assert.All(made, each => Assert.Single(each.Distinct()));
        Assert.Contains(made, each => each[0].Tries > 5); // The first, four more at once, and then some of the next four.
    }

    private static MapGenerationRules Rules(MatchFormat format) => TestMapRules.Shipped() with { Format = format };

    private static void CheckEveryShape(MatchFormat format)
    {
        MapGenerationRules rules = Rules(format);
        List<string> problems = new();
        foreach ((MapSettings settings, int seed, MapGenerationResult result) in GenerateEveryShape(7919, rules))
        {
            if (!result.Succeeded)
            {
                problems.Add($"{settings.Shape} seed {seed}: {result.FailureReason}");
                continue;
            }

            CheckMap(result.Map, format, rules, problems);
        }

        Assert.Equal(string.Empty, string.Join("\n", problems));
    }

    /// <summary>Every Shape's Maps for seeds seedStep × 1..SeedsPerShape, generated in parallel, in order.</summary>
    private static List<(MapSettings Settings, int Seed, MapGenerationResult Result)> GenerateEveryShape(int seedStep, MapGenerationRules rules)
    {
        List<(MapSettings Settings, int Seed)> maps = new();
        foreach (MapSettings settings in _shapes)
        {
            for (int seed = 1; seed <= SeedsPerShape; seed++)
            {
                maps.Add((settings, seed * seedStep));
            }
        }

        MapGenerationResult[] results = ParallelWork.Run(maps, m => MapGenerator.Generate(m.Settings, m.Seed, rules));
        List<(MapSettings, int, MapGenerationResult)> generated = new();
        for (int i = 0; i < maps.Count; i++)
        {
            generated.Add((maps[i].Settings, maps[i].Seed, results[i]));
        }

        return generated;
    }

    private static void CheckMap(GeneratedMap map, MatchFormat format, MapGenerationRules rules, List<string> problems)
    {
        string label = $"{format} {map.Settings.Shape} seed {map.Seed}";
        IReadOnlyList<SideId> sides = MatchFormats.Sides(format);
        if (map.HqCount != sides.Count)
        {
            problems.Add($"{label}: {map.HqCount} HQs for {sides.Count} Sides.");
            return;
        }

        Dictionary<SideId, GroundDistanceField> fields = new();
        foreach (SideId side in sides)
        {
            Vector3 hq = map.GetHqPosition(side);
            if (!map.Terrain.TryWorldToCell(hq, out _, out _))
            {
                problems.Add($"{label}: {side}'s HQ is off the Map.");
                return;
            }

            if (map.Terrain.EdgeDistanceMeters(CellOf(map, hq)) < rules.HqEdgeInset)
            {
                problems.Add($"{label}: {side}'s HQ sits closer than {rules.HqEdgeInset} m to the edge.");
            }

            fields[side] = FieldFrom(map, hq);
        }

        foreach (SideId side in sides)
        {
            foreach (SideId enemy in MatchFormats.EnemiesOf(format, side))
            {
                float meters = fields[side].MetersAt(CellOf(map, map.GetHqPosition(enemy)));
                if (float.IsInfinity(meters) || meters < rules.MinHqGroundDistance)
                {
                    problems.Add($"{label}: {side} and {enemy} HQs {meters} m apart by ground.");
                }
            }

            int starters = 0;
            foreach (GeneratedCluster cluster in map.Clusters)
            {
                if (cluster.Role == ClusterRole.Starter && cluster.Side == side)
                {
                    starters++;
                }
            }

            if (starters != map.Settings.StarterClustersPerSide * 2)
            {
                problems.Add($"{label}: {side} has {starters} Starter Clusters.");
            }
        }

        foreach (DefinitionId type in new[] { ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal })
        {
            float nearestOfAll = float.PositiveInfinity;
            float furthestOfAll = 0f;
            foreach (SideId side in sides)
            {
                float nearest = float.PositiveInfinity;
                foreach (GeneratedCluster cluster in map.Clusters)
                {
                    if (cluster.Good != type)
                    {
                        continue;
                    }

                    foreach (Vector3 deposit in cluster.Deposits)
                    {
                        int cell = CellOf(map, deposit);
                        if (!fields[side].IsReachable(cell))
                        {
                            problems.Add($"{label}: a {type} Deposit can't be reached from {side}'s HQ.");
                        }

                        nearest = Math.Min(nearest, fields[side].MetersAt(cell));
                    }
                }

                nearestOfAll = Math.Min(nearestOfAll, nearest);
                furthestOfAll = Math.Max(furthestOfAll, nearest);
            }

            // The fairness checks measure to a Deposit's edge; this raster check to its cell is a little looser.
            if (furthestOfAll - nearestOfAll > rules.NearestGoodTolerance + 2f)
            {
                problems.Add($"{label}: nearest {type} ranges from {nearestOfAll} m to {furthestOfAll} m across the Sides.");
            }
        }

        CheckEnemyHqPairs(map, format, rules, fields, label, problems);

        if (map.Fairness == null || !map.Fairness.Passed || map.Fairness.Sides.Count != sides.Count)
        {
            problems.Add($"{label}: fairness report missing, failed or not for every Side.");
        }
    }

    /// <summary>
    /// Equivalent pairs of enemy HQs are about as far apart by ground: in 2v2 every Side's nearer
    /// enemy HQ against every other Side's nearer one and its farther against theirs; in FFA each
    /// Side's nearest enemy HQ (ADR 0008).
    /// </summary>
    private static void CheckEnemyHqPairs(
        GeneratedMap map, MatchFormat format, MapGenerationRules rules, Dictionary<SideId, GroundDistanceField> fields, string label, List<string> problems)
    {
        IReadOnlyList<SideId> sides = MatchFormats.Sides(format);
        List<List<float>> byRank = new();
        foreach (SideId side in sides)
        {
            List<float> distances = new();
            foreach (SideId enemy in MatchFormats.EnemiesOf(format, side))
            {
                distances.Add(fields[side].MetersAt(CellOf(map, map.GetHqPosition(enemy))));
            }

            distances.Sort();
            for (int rank = 0; rank < distances.Count; rank++)
            {
                if (byRank.Count <= rank)
                {
                    byRank.Add(new List<float>());
                }

                byRank[rank].Add(distances[rank]);
            }
        }

        int ranks = MatchFormats.IsFreeForAll(format) ? 1 : byRank.Count;
        for (int rank = 0; rank < ranks; rank++)
        {
            float shortest = float.PositiveInfinity;
            float longest = 0f;
            foreach (float meters in byRank[rank])
            {
                shortest = Math.Min(shortest, meters);
                longest = Math.Max(longest, meters);
            }

            if (shortest < longest * (1f - rules.EnemyHqDistanceTolerance))
            {
                problems.Add($"{label}: enemy HQ pair {rank + 1} ranges from {shortest} m to {longest} m across the Sides.");
            }
        }
    }

    private static int CellOf(GeneratedMap map, Vector3 point)
    {
        map.Terrain.TryWorldToCell(point, out int x, out int z);
        return map.Terrain.Index(x, z);
    }

    private static GroundDistanceField FieldFrom(GeneratedMap map, Vector3 point) => GroundDistanceField.From(map.Terrain, CellOf(map, point));
}
