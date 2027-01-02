using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>The frozen ponds of a world (<see cref="FrozenWaterRecord"/>): where the generator lays them, and what walking on one is like.</summary>
public sealed class FrozenWaterTests
{
    /// <summary>Over every mode, preset, size and Format, on the Maps <see cref="FillPlacementTests"/> looks at: the Map is the one it would be without water, with some clumps of the fill opened, and the pond near each HQ is as large as that of the others.</summary>
    [Fact]
    public void PondsOnlyOpenGroundThatTheFillClosedAndAreAsLargeNearEveryHq()
    {
        string[] problems = ParallelWork.Run([.. FilledMaps.Sample(1).Where(c => c.Played.Water != null)], c =>
        {
            FrozenWaterRecord water = c.Played.Water!;
            if (c.Make(out string problem) is not GeneratedMap map || TestMaps.Generate(c.Map, c.Seed, c.Rules with { Water = null }).Map is not GeneratedMap dry)
            {
                return problem;
            }

            int[] wet = [.. Enumerable.Range(0, map.Terrain.CellCount).Where(map.Terrain.IsWater)];
            Vector3[] hqs = FilledMapChecks.Hqs(map);
            bool isSame = hqs.SequenceEqual(FilledMapChecks.Hqs(dry)) && map.Clusters.SelectMany(cluster => cluster.Deposits).SequenceEqual(dry.Clusters.SelectMany(cluster => cluster.Deposits))
                && map.Fill != null && dry.Fill != null && map.Fill.Pieces.All(new HashSet<Vector3>(dry.Fill.Pieces).Contains);
            bool onlyOpens = wet.All(cell => dry.Fill!.Covers(cell) && !map.Fill!.Covers(cell));
            int[] near = [.. hqs.Select(hq => wet.Count(cell => map.Terrain.CellCenter(cell) is var at && hqs.MinBy(other => Flat(other, at)) == hq && Flat(hq, at) <= water.HqReach))];
            int piece = map.Fill!.FootprintCells * map.Fill.FootprintCells;
            // Ponds are as large at every HQ, but some of one may lie out of its reach.

            // What one only gets to over a place kept free stays shut: else everybody would walk over that place, until something stands there.
            bool[] before = ReachedRound(dry);
            bool[] after = ReachedRound(map);
            bool keepsShut = Enumerable.Range(0, before.Length).All(cell => before[cell] || !after[cell] || dry.Fill!.Covers(cell));
            return isSame && onlyOpens && keepsShut && 2 * (near.Max() - near.Min()) < water.NearHq * piece
                ? "" : $"{c}: same {isSame}, opens {onlyOpens}, keeps shut {keepsShut}, {wet.Length} cells, {string.Join(", ", near)} near the HQs";
        });

        Assert.True(problems.All(problem => problem.Length == 0), string.Join('\n', problems.Where(problem => problem.Length > 0)));
    }

    /// <summary>The open cells somebody gets to from an HQ without walking over a place the Map keeps free.</summary>
    private static bool[] ReachedRound(GeneratedMap map)
    {
        MapTerrain terrain = map.Terrain;
        bool[] reached = new bool[terrain.CellCount];
        Stack<int> open = new(FilledMapChecks.Hqs(map).Select(hq => terrain.TryWorldToCell(hq, out int x, out int z) ? terrain.Index(x, z) : 0));
        while (open.TryPop(out int cell))
        {
            foreach ((int x, int z) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) }.Select(step => (terrain.XOf(cell) + step.Item1, terrain.ZOf(cell) + step.Item2)))
            {
                if (terrain.IsWalkable(x, z) && terrain.Index(x, z) is int beside && !reached[beside] && !map.Fill!.Covers(beside) && terrain.CanStep(cell, beside)
                    && !map.Reserved.Any(place => place.Overlaps(terrain.CellCenter(beside), 0.1f, 0.1f)))
                {
                    reached[beside] = true;
                    open.Push(beside);
                }
            }
        }

        return reached;
    }

    /// <summary>Two walk as far side by side, one of them over a pond. A road across it takes the slowness away, and nothing else is built there.</summary>
    [Fact]
    public void WhoWalksOverIceIsSlowerWithoutARoadAndNobodyBuildsOnIt()
    {
        float onLand = Walked(isIcy: false, hasRoad: false);
        float onIce = Walked(isIcy: true, hasRoad: false);
        int percent = ShippedDefinitions.Create().EnvironmentOrDefault(TestColonies.LongFrost).Water!.SpeedPercent;
        Assert.InRange(onIce / onLand, (percent / 100f) - 0.05f, (percent / 100f) + 0.05f);
        Assert.InRange(Walked(isIcy: true, hasRoad: true), onLand * 0.97f, float.MaxValue);

        Match match = Begin(isIcy: true);
        Assert.Equal(OrderRejection.UnbuildableGround, TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, new Vector3(0f, 0f, 12f)).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, new Vector3(0f, 0f, 0f)).Rejection);
    }

    /// <summary>How far a Robot gets in three seconds along the middle of where the pond lies or doesn't, in metres.</summary>
    private static float Walked(bool isIcy, bool hasRoad)
    {
        Match match = Begin(isIcy);
        if (hasRoad)
        {
            TestRoads.Lay(match, RoadKind.Dirt, new Vector3(-9f, 0f, 12f), new Vector3(9f, 0f, 12f));
        }

        EntityId walker = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(-8f, 0f, 12f));
        TestOrders.Move(match, [walker], new Vector3(8f, 0f, 12f));
        Vector3 from = match.GetUnit(walker).Position;
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        return Flat(from, match.GetUnit(walker).Position);
    }

    /// <summary>Robots, whose roads are there at once, on flat ground with a pond from (-10, 6) to (10, 18), or without.</summary>
    private static Match Begin(bool isIcy)
    {
        var terrain = MapTerrain.CreateFlat(64, 64);
        for (int cell = 0; isIcy && cell < terrain.CellCount; cell++)
        {
            if (terrain.CellCenter(cell) is { X: > -10f and < 10f, Z: > 6f and < 18f })
            {
                terrain.SetWater(cell);
            }
        }

        GeneratedMap map = new(new MapSettings(MapShape.Square, 64, 64), 1, 0, terrain, new Vector3(-20f, 0f, -10f), new Vector3(20f, 0f, -10f), []);
        Match match = TestColonies.BeginOn(map, TestFactions.Clankers, world: TestColonies.LongFrost);
        TestMatches.RunTicks(match, 2);
        return match;
    }

    private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
}
