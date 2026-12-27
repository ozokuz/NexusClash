using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>Places a Map keeps free are fair for whoever they are for, and nothing else of the Map stands there.</summary>
public sealed class PlaceReservationTests
{
    private static readonly DefinitionId _use = new("test_ground");

    private static readonly PlaceSetRules _rules = new() { Use = _use, Sets = 3, LeastSets = 1, Cells = 8, ClearCells = 1, UnfairPerMille = 150, LeastWayPerMille = 250, MostWayPerMille = 900, LeastSpacing = 14 };

    /// <summary>The Pathfinder's own ways are the judge: they are measured quite unlike the ones the places are chosen by.</summary>
    [Theory]
    [InlineData(MatchFormat.OneVsOne)]
    [InlineData(MatchFormat.TwoVsTwo)]
    [InlineData(MatchFormat.FreeForAllThree)]
    [InlineData(MatchFormat.FreeForAllFour)]
    public void KeptPlacesAreFairAndFree(MatchFormat format)
    {
        PlaceSetRules[] sets =
        [
            _rules,
            _rules with { Sharing = PlaceSharing.OnePerSide, Sets = 1, UnfairPerMille = 250, LeastWayPerMille = 150, MostWayPerMille = 600 },
            _rules with { Sharing = PlaceSharing.OnePerPair, Sets = 1, UnfairPerMille = 250 },
        ];
        ParallelWork.Run([.. Enumerable.Range(1, 6)], seed =>
        {
            GeneratedMap map = Generate(seed, format, [.. sets]);
            DotRecastPathfinder pathfinder = TestMaps.Pathfinder(map.Terrain);

            Assert.Contains(map.Reserved, place => place.Sharing == PlaceSharing.Everyone);
            foreach (IGrouping<int, ReservedPlace> set in map.Reserved.GroupBy(place => place.Set))
            {
                List<float> ways = [];
                foreach (ReservedPlace place in set)
                {
                    AssertFree(map, place);
                    var byTeam = MatchFormats.Sides(format).GroupBy(side => MatchFormats.TeamOf(format, side))
                        .ToDictionary(team => team.Key, team => team.Where(side => place.Sharing != PlaceSharing.OnePerSide || place.For.Contains(side) || !team.Any(place.For.Contains))
                            .Min(side => LengthOf(pathfinder, map.GetHqPosition(side), place.Position)));
                    TeamId[] concerned = [.. place.For.Select(side => MatchFormats.TeamOf(format, side)).Distinct()];
                    ways.AddRange(concerned.Select(team => byTeam[team]));
                    Assert.All(byTeam.Where(team => !concerned.Contains(team.Key)), other => Assert.True(other.Value > concerned.Max(team => byTeam[team]), $"Seed {seed}: {place} lies nearer to somebody else."));
                }

                Assert.True(ways.Min() > ways.Max() * 0.65f, $"Seed {seed}, {set.First().Sharing}: ways of {string.Join(", ", ways.Select(way => $"{way:F0}"))} m.");
            }

            return true;
        });
    }

    [Fact]
    public void AMapThatKeepsNoPlaceIsTheOneItWasBeforeAndOneThatDoesIsAnother()
    {
        GeneratedMap without = Generate(3, MatchFormat.OneVsOne, []);
        GeneratedMap with = Generate(3, MatchFormat.OneVsOne, [_rules]);

        Assert.Empty(without.Reserved);
        Assert.Equal(TestMaps.Generate(TestMapSettings.Default, 3, TestMapRules.Shipped()).Map!.Fingerprint, without.Fingerprint);
        Assert.NotEqual(without.Fingerprint, with.Fingerprint);
        Assert.Equal(with.Fingerprint, MapGenerator.Generate(TestMapSettings.Default, 3, TestMapRules.Shipped() with { Reserved = [_rules] }).Map!.Fingerprint);
    }

    /// <summary>A Map is better than none: one on which no fair place can be found is still made.</summary>
    [Fact]
    public void AMapWithoutRoomForAPlaceIsMadeAllTheSame()
    {
        GeneratedMap map = Generate(1, MatchFormat.OneVsOne, [_rules with { Cells = 94 }]);

        Assert.Empty(map.Reserved);
    }

    /// <summary>On a hilly Map the way round a closed place may climb, but never ends at a Cliff, and every HQ keeps the ground it builds on.</summary>
    [Fact]
    public void ClosedPlacesCutNothingOffAndLeaveEveryHqRoomToBuild()
    {
        PlaceSetRules closed = _rules with { Sharing = PlaceSharing.OnePerSide, Sets = 1, Cells = 14, ClearCells = 2, UnfairPerMille = 250, IsClosed = true };
        MapSettings highlands = TestMapSettings.BuiltIn.Single(preset => preset.Name == "Highlands").Map;
        ParallelWork.Run([.. Enumerable.Range(1, 12)], seed =>
        {
            GeneratedMap map = TestMaps.Generate(highlands, seed, TestMapRules.Shipped() with { Format = MatchFormat.TwoVsTwo, Reserved = [closed] }).Map!;
            GroundRect[] solid = [.. map.Reserved.Select(place => GroundRect.Around(place.Position, place.Size))];
            Assert.True(map.Terrain.TryWorldToCell(map.GetHqPosition(SideId.Cyan), out int x, out int z));
            var open = GroundDistanceField.From(map.Terrain, map.Terrain.Index(x, z));
            var shut = GroundDistanceField.From(map.Terrain, map.Terrain.Index(x, z), solid);
            for (int cell = 0; cell < map.Terrain.CellCount; cell++)
            {
                Assert.True(!open.IsReachable(cell) || shut.IsReachable(cell) || map.Reserved.Any(place => place.Overlaps(map.Terrain.CellCenter(cell), 1f, 1f)), $"Seed {seed}: no way to {map.Terrain.CellCenter(cell)}.");
            }

            Assert.All(MatchFormats.Sides(MatchFormat.TwoVsTwo), side =>
                Assert.DoesNotContain(map.Reserved, place => Vector3.Distance(place.Position with { Y = 0f }, map.GetHqPosition(side) with { Y = 0f }) < TestMapRules.Shipped().BuildableAreaRadius + (place.Size.X / 2f)));
            return true;
        });
    }

    private static GeneratedMap Generate(int seed, MatchFormat format, ValueList<PlaceSetRules> reserved)
    {
        MapSettings settings = format == MatchFormat.OneVsOne ? TestMapSettings.Default : TestMapSettings.Standard(MapShape.Square, 128, 128);
        MapGenerationResult result = TestMaps.Generate(settings, seed, TestMapRules.Shipped() with { Format = format, Reserved = reserved });
        return result.Map ?? throw new InvalidOperationException($"Seed {seed}: {result.FailureReason}");
    }

    private static void AssertFree(GeneratedMap map, ReservedPlace place)
    {
        Assert.DoesNotContain(map.Clusters.SelectMany(cluster => cluster.Deposits), deposit => place.Overlaps(deposit, 1f, 1f));
        float level = map.Terrain.HeightAt(place.Position);
        for (float x = 0.5f - (place.Size.X / 2f); x < place.Size.X / 2f; x++)
        {
            for (float z = 0.5f - (place.Size.Y / 2f); z < place.Size.Y / 2f; z++)
            {
                Assert.Equal(level, map.Terrain.HeightAt(place.Position + new Vector3(x, 0f, z)));
            }
        }

        Assert.DoesNotContain(map.Obstacles, obstacle => place.Overlaps(obstacle.GroundCenter, obstacle.Size.X / 2f, obstacle.Size.Z / 2f));
    }

    private static float LengthOf(DotRecastPathfinder pathfinder, Vector3 from, Vector3 to)
    {
        NavPath path = pathfinder.FindPath(from, to);
        Assert.True(path.IsComplete, $"No way from {from} to {to}.");
        return path.Corners.Zip(path.Corners.Skip(1), Vector3.Distance).Sum();
    }
}
