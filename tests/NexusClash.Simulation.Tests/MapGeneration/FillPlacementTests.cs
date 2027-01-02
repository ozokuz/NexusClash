using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Threading;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>What covers a Map (<see cref="GeneratedFill"/>), over a sample of worlds, Match modes, presets, sizes, Formats and densities. FILL_ROUNDS=20 tries twenty times as many Maps.</summary>
public sealed class FillPlacementTests
{
    private static readonly int _rounds = int.Parse(Environment.GetEnvironmentVariable("FILL_ROUNDS") ?? "1", CultureInfo.InvariantCulture);

    [Fact]
    public void NobodyWalksThroughAClosedPartOnTheNavmesh()
    {
        string[] problems = ParallelWork.Run([.. FilledMaps.Sample(_rounds), .. FilledMaps.Uneven(_rounds)], c =>
        {
            if (c.Make(out string problem) is not GeneratedMap map)
            {
                return problem;
            }

            DotRecastPathfinder pathfinder = WithEverythingOn(map, c);
            MapTerrain terrain = map.Terrain;
            int[] ways = [.. FilledMapChecks.Hqs(map).Select(hq => IslandNear(pathfinder, hq, 8f))];
            int[] deep = [.. FilledMapChecks.Deep(map)];
            // The navmesh cuts the corner of a piece by some centimetres, so the middle of a cell half a metre inside has to be nearer than that.
            int[] walked = [.. deep.Where(cell => ways.Contains(IslandNear(pathfinder, terrain.GroundPoint(cell), 0.25f)))];
            bool isOne = ways.All(way => way > 0 && way == ways[0]);
            if (c.Played.Fills[0].IsMass)
            {
                // Without gaps it is closed however narrow it is.
                int bare = FilledMapChecks.Bare(map).Count();
                if (bare > 0)
                {
                    return $"{c}: {bare} cells of the mass lie under no piece";
                }
            }
            else if (FilledMapChecks.TooNarrow(map).ToArray() is { Length: > 0 } narrow)
            {
                return $"{c}: {narrow.Length} cells are called closed in strips too narrow for it, first {terrain.CellCenter(narrow[0])}";
            }

            return isOne && walked.Length == 0 && deep.Length > 0 ? "" : $"{c}: {walked.Length} of {deep.Length} deep cells can be walked to, HQs on {string.Join(", ", ways)}, first {(walked.Length > 0 ? terrain.CellCenter(walked[0]) : default)}";
        });

        AssertNone(problems);
    }

    [Fact]
    public void TwoSeparateWaysJoinTheHqsAndEverythingElseIsReachedWithoutRemovingAnything()
    {
        string[] problems = ParallelWork.Run([.. FilledMaps.Sample(_rounds), .. FilledMaps.Uneven(_rounds)], c =>
        {
            if (c.Make(out string problem) is not GeneratedMap map)
            {
                return problem;
            }

            List<string> wrong = [];
            Vector3[] hqs = FilledMapChecks.Hqs(map);
            foreach (IGrouping<(SideId From, SideId To), FillWay> pair in map.Fill!.Ways.GroupBy(way => (way.From, way.To)))
            {
                Vector3 from = map.GetHqPosition(pair.Key.From);
                Vector3 to = map.GetHqPosition(pair.Key.To);
                FillWay[] two = [.. pair];
                bool isApart = two[0].Points.Where(IsAway).All(point => two[1].Points.All(other => Flat(point, other) >= c.Rules.FillLayout.WayWidthMax - 1f));
                bool IsAway(Vector3 point) => Flat(point, from) > c.Rules.FillLayout.HqClearing + c.Rules.FillLayout.HqClearingSpread && Flat(point, to) > c.Rules.FillLayout.HqClearing + c.Rules.FillLayout.HqClearingSpread;
                if (two.Length != 2 || !isApart || two.Any(way => Flat(way.Points[0], from) > 2f || Flat(way.Points[^1], to) > 2f))
                {
                    wrong.Add($"the ways from {pair.Key.From} to {pair.Key.To}");
                }
            }

            bool[] walked = FilledMapChecks.Walked(map, c.Rules, hqs[0]);
            wrong.AddRange(map.Fill.Ways.Where(way => !way.Points.All(point => IsNear(point, 0f))).Select(way => $"a closed way from {way.From} to {way.To} at {way.Points.First(point => !IsNear(point, 0f))}"));
            wrong.AddRange(hqs.Where(hq => !map.Fill.Ways.Any(way => map.GetHqPosition(way.From) == hq || map.GetHqPosition(way.To) == hq)).Select(hq => $"no way to the HQ at {hq}"));
            wrong.AddRange(map.Clusters.SelectMany(cluster => cluster.Deposits).Where(deposit => !IsNear(deposit, 1f + c.Rules.InteractionReach)).Select(deposit => $"the Deposit at {deposit}"));
            // A building goes straight onto a Deposit it stands on: a piece that only touches the corner of its site would have to be cleared first.
            Vector2 piece = new(map.Fill.FootprintCells * MapTerrain.CellSize);
            wrong.AddRange(from cluster in map.Clusters
                           let cells = c.Rules.RawResources.First(raw => raw.Good == cluster.Good).SiteCells
                           where cells > 0
                           from deposit in cluster.Deposits
                           where map.Fill.Pieces.Any(at => Match.IsInWayOf(new NavFootprint(deposit, new Vector2(cells * MapTerrain.CellSize)), at, piece, OpenCountry.Definitions.Rules.PlacementDepositClearancePadding))
                           select $"the site on the Deposit at {deposit}");
            wrong.AddRange(map.Reserved.Where(place => place.Use != c.Rules.ClosedRamp?.Use && !IsNear(place.Position, (place.Size.X * 0.5f) + c.Rules.InteractionReach)).Select(place => $"the {place.Use} at {place.Position}"));
            wrong.AddRange(map.Terrain.Ramps.SelectMany(ramp => new[] { ramp.TopLanding(map.Terrain), ramp.BottomLanding(map.Terrain) }).Where(end => !IsNear(end, 1f)).Select(end => $"the Ramp at {end}"));
            return wrong.Count == 0 ? "" : $"{c}: {string.Join(", ", wrong)}";

            bool IsNear(Vector3 at, float reach) => FilledMapChecks.IsWalkedNear(map.Terrain, walked, at, reach);
        });

        AssertNone(problems);
    }

    /// <summary>The bays may take a little of the mass, but nearly all of it stays: with none of it no side would be straight either.</summary>
    [Fact]
    public void NoSideOfAMassWithAnUnevenOutlineRunsStraightForLong()
    {
        int covered = 0;
        int even = 0;
        string[] problems = ParallelWork.Run(FilledMaps.Uneven(_rounds), c =>
        {
            if (c.Make(out string problem) is not GeneratedMap map)
            {
                return problem;
            }

            Interlocked.Add(ref covered, map.Fill!.CoveredPerMille);
            Interlocked.Add(ref even, (c with { World = FilledMaps.Definitions.Environments.First(world => world.Id == c.World.Id), IsUneven = false }).Make(out _)?.Fill!.CoveredPerMille ?? 0);
            (float metres, Vector3 at) = FilledMapChecks.LongestStraightSide(map);
            return metres <= c.Rules.FillLayout.LongestStraightSide ? "" : $"{c}: {metres:F1} m straight from {at}";
        });

        AssertNone(problems);
        Assert.InRange(covered, even * 0.9f, even);
    }

    /// <summary>Counted here from the pieces on the finished Map: the nearest one of each HQ in a straight line, and the most within reach of a spot that the HQ's Starter Clusters could have.</summary>
    [Fact]
    public void EveryHqHasAboutAsMuchRoomAndAsManyPiecesInReach()
    {
        FilledMaps.Case[] cases = [.. FilledMaps.Sample(_rounds).Where(c => c.Played.Fills[0].IsGathered), .. FilledMaps.Uneven(_rounds)];
        string[] problems = ParallelWork.Run(cases, c =>
        {
            if (c.Make(out string problem) is not GeneratedMap map)
            {
                return problem;
            }

            float[] nearest = [.. FilledMapChecks.Hqs(map).Select(hq => map.Fill!.Pieces.Min(piece => Flat(piece, hq)))];
            int[] free = [.. FilledMapChecks.Hqs(map).Select(hq => FilledMapChecks.FreeCells(map, hq, c.Rules.BuildableAreaRadius))];
            bool isFair = (!c.Played.Fills[0].IsGathered || nearest.Max() - nearest.Min() <= c.Rules.NearestGoodTolerance) && free.Min() >= free.Max() * 0.7f;
            return isFair ? "" : $"{c}: first pieces at {string.Join(", ", nearest)} m, free cells {string.Join(", ", free)}";
        });

        AssertNone(problems);
    }

    [Fact]
    public void PiecesStandInNoRowsAlongAnEdgeOfTheMapNorLikeAnOrchard()
    {
        const int mostInARow = 6;
        const float mostInLines = 0.12f;
        string[] problems = ParallelWork.Run([.. FilledMaps.Sample(_rounds).Where(c => !c.Played.Fills[0].IsMass && c.Map.Shape is MapShape.Square or MapShape.Rectangle)], c =>
        {
            if (c.Make(out string problem) is not GeneratedMap map)
            {
                return problem;
            }

            int row = FilledMapChecks.LongestRowAtAnEdge(map, c.Played.Fills[0].Footprint.X);
            float inLines = FilledMapChecks.ShareInLines(map, 4);
            return row <= mostInARow && inLines <= mostInLines ? "" : $"{c}: {row} in a row at an edge, {inLines:P1} in even lines";
        });

        AssertNone(problems);
    }

    /// <summary>On a Map with closed woods over its middle, where the only free spots are holes that nobody gets to.</summary>
    [Fact]
    public void ANewUnitStepsOutWhereItGetsToItsHqThoughClosedWoodsCoverTheMiddle()
    {
        const int seed = 7;
        Match match = StandardMatches.Create(seed, MatchFormat.OneVsOne, [TestFactions.Clankers, TestFactions.Clankers], catalogue: FilledMaps.Definitions);
        IPathfinder pathfinder = match.Pathfinder;
        foreach (SideId side in MatchFormats.Sides(MatchFormat.OneVsOne))
        {
            BuildingState hq = match.Buildings.First(building => building.Side == side);
            int own = pathfinder.IslandAt(NearestPoint(pathfinder, hq.Position));
            Assert.NotEqual(own, pathfinder.IslandAt(NearestPoint(pathfinder, Vector3.Zero)));

            Assert.True(TestMatches.Order(match, side, MatchOrder.DebugSpawnUnit(side, hq.Id, TestMatches.Worker)).Succeeded);
            Vector3 at = match.Units.Last().Position;
            Assert.Equal(own, pathfinder.IslandAt(at));
            Assert.InRange(Flat(at, hq.Position), 0f, hq.Footprint.X);
        }

        static Vector3 NearestPoint(IPathfinder pathfinder, Vector3 at) => pathfinder.TryFindNearestPoint(at, out Vector3 near, new Vector3(8f, 1f, 8f)) ? near : default;
    }

    /// <summary>What stands in groups among the pieces is as much near every HQ, where somebody walks up to it, and elsewhere near none.</summary>
    [Fact]
    public void EveryHqHasAsLargeAGroupNearItOfWhatStandsAmongThePieces()
    {
        string[] problems = ParallelWork.Run([.. FilledMaps.Sample(_rounds).Where(c => c.Played.Fills.Any(fill => fill.Among != null)), .. FilledMaps.WithFewPines], c =>
        {
            if (c.Make(out string problem) is not GeneratedMap map)
            {
                return problem;
            }

            GeneratedFill laid = map.Fill!;
            FillRecord fill = c.Played.Fills.First(fill => fill.Among != null);
            FillGroupRecord rule = fill.Among!;
            Vector3[] hqs = FilledMapChecks.Hqs(map);
            Vector3[] pieces = [.. laid.Pieces.Where((_, i) => laid.FillOf(i) == fill.Id)];
            int[] near = [.. hqs.Select(hq => pieces.Count(piece => hqs.MinBy(other => Flat(other, piece)) == hq && Flat(hq, piece) <= rule.HqReach))];
            bool[] walked = FilledMapChecks.Walked(map, c.Rules, hqs[0]);
            bool[] isReached = [.. hqs.Select(hq => pieces.Where(piece => Flat(hq, piece) <= rule.HqReach).Any(piece => FilledMapChecks.IsWalkedNear(map.Terrain, walked, piece, fill.Footprint.X)))];

            // Its share is of the pieces there were before ponds took some. Each HQ has its group even where that is more, and there are others only where the share leaves enough for one.
            int all = c.Played.Water == null ? laid.Pieces.Count : TestMaps.Generate(c.Map, c.Seed, c.Rules with { Water = null }).Map!.Fill!.Pieces.Count;
            int share = all * rule.PerMille / 1000;
            int atHqs = hqs.Length * rule.NearHq;
            bool isEnough = pieces.Length <= Math.Max(share, atHqs) && (share - atHqs < rule.Least || pieces.Length > near.Sum());
            return near.Min() >= rule.NearHq / 2 && near.Max() - near.Min() <= 2 && isReached.All(reached => reached) && isEnough
                ? "" : $"{c}: {string.Join(", ", near)} near the HQs, reached {string.Join(", ", isReached)}, {pieces.Length} of {all} pieces, where {share} are its share";
        });

        AssertNone(problems);
    }

    private static void AssertNone(string[] problems) => Assert.True(problems.All(problem => problem.Length == 0), string.Join('\n', problems.Where(problem => problem.Length > 0)));

    private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    /// <summary>The island of the navmesh within <paramref name="reach"/> of a spot; -1 for none. A search finds ground further off than it was asked for where a large polygon lies.</summary>
    private static int IslandNear(DotRecastPathfinder pathfinder, Vector3 at, float reach) =>
        pathfinder.TryFindNearestPoint(at, out Vector3 near, new Vector3(reach, 1f, reach)) && Flat(near, at) <= reach ? pathfinder.IslandAt(near) : -1;

    /// <summary>The navmesh of <paramref name="map"/> as a match has it, with every Deposit and piece on it. A Unit's size doesn't matter there: the walls are half a metre off, and footprints as large as they are.</summary>
    internal static DotRecastPathfinder WithEverythingOn(GeneratedMap map, FilledMaps.Case c)
    {
        DotRecastPathfinder pathfinder = new(map.Terrain);
        int id = 1;
        foreach (Vector3 deposit in map.Clusters.SelectMany(cluster => cluster.Deposits))
        {
            pathfinder.SetFootprint(new EntityId(id++), new NavFootprint(deposit, c.Rules.DepositFootprint));
        }

        foreach (Vector3 piece in map.Fill!.Pieces)
        {
            pathfinder.SetFootprint(new EntityId(id++), new NavFootprint(piece, c.Played.Fills[0].Footprint));
        }

        pathfinder.ApplyChanges();
        return pathfinder;
    }
}
