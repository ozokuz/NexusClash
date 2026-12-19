using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.World.MapGeneration;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.MapGeneration;

/// <summary>Checks generated Obstacles through the finished Map and its walkable terrain.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MapObstacleTests
{
    [TestCase(MapShape.Square)]
    [TestCase(MapShape.Rectangle)]
    [TestCase(MapShape.Round)]
    [TestCase(MapShape.Hourglass)]
    [TestCase(MapShape.Irregular)]
    public void HigherDensityBlocksMoreGroundWhileHqsAndClustersStayReachable(MapShape shape)
    {
        MapSettings settings = new(shape, 96, 112) { ObstacleBias = 40 };
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
        const int seed = 4242;
        GeneratedMap open = Generate(settings, seed, rules);
        GeneratedMap sparse = Generate(settings with { ObstacleDensity = 35 }, seed, rules);
        GeneratedMap dense = Generate(settings with { ObstacleDensity = 100 }, seed, rules);

        AssertThat(open.Obstacles.Count).IsEqual(0);
        AssertThat(sparse.Obstacles.Count).IsGreater(0);
        AssertThat(dense.Obstacles.Count).IsGreater(sparse.Obstacles.Count);
        AssertThat(BlockedCells(open.Terrain).Length).IsEqual(0);
        AssertThat(BlockedCells(sparse.Terrain).Length).IsGreater(0);
        AssertThat(BlockedCells(dense.Terrain).Length).IsGreater(BlockedCells(sparse.Terrain).Length);

        foreach (GeneratedMap map in new[] { sparse, dense })
        {
            MapTerrain terrain = map.Terrain;
            Vector2 halfHq = rules.HqFootprint / 2f;
            AssertThat(terrain.IsAreaWalkable(map.PlayerHq, halfHq.X, halfHq.Y)).IsTrue();
            AssertThat(terrain.IsAreaWalkable(map.OrangeHq, halfHq.X, halfHq.Y)).IsTrue();
            var fromPlayer = GroundDistanceField.From(terrain, CellAt(terrain, map.PlayerHq));
            var fromOrange = GroundDistanceField.From(terrain, CellAt(terrain, map.OrangeHq));
            AssertThat(fromPlayer.IsReachable(CellAt(terrain, map.OrangeHq))).IsTrue();
            foreach (GeneratedCluster cluster in map.Clusters)
            {
                foreach (Vector3 deposit in cluster.Deposits)
                {
                    int cell = CellAt(terrain, deposit);
                    AssertThat(fromPlayer.IsReachable(cell)).IsTrue();
                    AssertThat(fromOrange.IsReachable(cell)).IsTrue();
                }
            }

            AssertThat(map.Fairness!.Passed).IsTrue();
        }
    }

    [TestCase(17)]
    [TestCase(4242)]
    [TestCase(12345)]
    public void ChokepointBiasNarrowsTheWidestRouteBetweenHqs(int seed)
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
        MapSettings settings = MatchSettings.Default.Map with { ObstacleDensity = 55 };
        GeneratedMap spread = Generate(settings, seed, rules);
        GeneratedMap chokepoints = Generate(settings with { ObstacleBias = 100 }, seed, rules);

        AssertThat(WidestCrossingClearance(chokepoints)).IsLess(WidestCrossingClearance(spread));
    }

    [TestCase]
    public void SameSeedAndSettingsGiveTheSameObstacles()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
        MapSettings settings = MatchSettings.Default.Map with { ObstacleDensity = 55, ObstacleBias = 100 };
        GeneratedMap first = Generate(settings, 12345, rules);
        GeneratedMap second = Generate(settings, 12345, rules);

        AssertThat(first.Obstacles.Count).IsGreater(0);
        AssertThat(second.Obstacles.ToArray()).ContainsExactly(first.Obstacles.ToArray());
        AssertThat(BlockedCells(second.Terrain)).ContainsExactly(BlockedCells(first.Terrain));
        AssertThat(first.Fingerprint).IsEqual(GoldenObstacleFingerprint);
    }

    private const string GoldenObstacleFingerprint = "D3987D1A89E3EEDD";

    // Measure the widest route across the middle half of the Map between the HQs, allowing
    // detours. Clearance at the starting HQs would otherwise cap the width of even an open field.
    private static int WidestCrossingClearance(GeneratedMap map)
    {
        int lower = 0;
        int upper = Math.Max(map.Terrain.CellsX, map.Terrain.CellsZ);
        while (upper - lower > 1)
        {
            int clearance = (lower + upper) / 2;
            if (HasCrossing(map, clearance))
            {
                lower = clearance;
            }
            else
            {
                upper = clearance;
            }
        }

        return lower;
    }

    private static bool HasCrossing(GeneratedMap map, int clearance)
    {
        MapTerrain terrain = map.Terrain;
        Vector3 axis = (map.OrangeHq - map.PlayerHq) with { Y = 0f };
        Vector3 midpoint = (map.PlayerHq + map.OrangeHq) / 2f;
        float centralBand = axis.LengthSquared() / 4f;
        int goal = CellAt(terrain, map.OrangeHq);
        int start = CellAt(terrain, map.PlayerHq);
        Vector2I[] steps = { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down };
        bool[] visited = new bool[terrain.CellCount];
        Queue<int> queue = new();
        queue.Enqueue(start);
        visited[start] = true;
        while (queue.TryDequeue(out int cell))
        {
            if (cell == goal)
            {
                return true;
            }

            foreach (Vector2I step in steps)
            {
                int x = terrain.XOf(cell) + step.X;
                int z = terrain.ZOf(cell) + step.Y;
                if (!terrain.IsWalkable(x, z))
                {
                    continue;
                }

                int next = terrain.Index(x, z);
                if (visited[next])
                {
                    continue;
                }

                visited[next] = true;
                bool inMiddle = Math.Abs((terrain.CellCenter(next) - midpoint).Dot(axis)) <= centralBand;
                if (!inMiddle || terrain.EdgeDistanceMeters(next) >= clearance)
                {
                    queue.Enqueue(next);
                }
            }
        }

        return false;
    }

    private static GeneratedMap Generate(MapSettings settings, int seed, MapGenerationRules rules)
    {
        MapGenerationResult result = MapGenerator.Generate(settings, seed, rules);
        AssertThat(result.Succeeded).OverrideFailureMessage($"{settings}, seed {seed}: {result.FailureReason}").IsTrue();
        return result.Map!;
    }

    private static int[] BlockedCells(MapTerrain terrain)
        => Enumerable.Range(0, terrain.CellCount).Where(terrain.IsBlocked).ToArray();

    private static int CellAt(MapTerrain terrain, Vector3 position)
    {
        AssertThat(terrain.TryWorldToCell(position, out int x, out int z)).IsTrue();
        return terrain.Index(x, z);
    }
}
