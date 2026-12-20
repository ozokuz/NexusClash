using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>Checks generated Obstacles through the finished Map and its walkable terrain.</summary>
public sealed class MapObstacleTests
{
    [Theory]
    [InlineData(MapShape.Square)]
    [InlineData(MapShape.Rectangle)]
    [InlineData(MapShape.Round)]
    [InlineData(MapShape.Hourglass)]
    [InlineData(MapShape.Irregular)]
    public void HigherDensityBlocksMoreGroundWhileHqsAndClustersStayReachable(MapShape shape)
    {
        MapSettings settings = new(shape, 96, 112) { ObstacleBias = 40 };
        MapGenerationRules rules = TestMapRules.Shipped();
        const int seed = 4242;
        GeneratedMap open = Generate(settings, seed, rules);
        GeneratedMap sparse = Generate(settings with { ObstacleDensity = 35 }, seed, rules);
        GeneratedMap dense = Generate(settings with { ObstacleDensity = 100 }, seed, rules);

        Assert.Empty(open.Obstacles);
        Assert.True(sparse.Obstacles.Count > 0);
        Assert.True(dense.Obstacles.Count > sparse.Obstacles.Count);
        Assert.Empty(BlockedCells(open.Terrain));
        Assert.True(BlockedCells(sparse.Terrain).Length > 0);
        Assert.True(BlockedCells(dense.Terrain).Length > BlockedCells(sparse.Terrain).Length);

        foreach (GeneratedMap map in new[] { sparse, dense })
        {
            MapTerrain terrain = map.Terrain;
            Vector2 halfHq = rules.HqFootprint / 2f;
            Assert.True(terrain.IsAreaWalkable(map.PlayerHq, halfHq.X, halfHq.Y));
            Assert.True(terrain.IsAreaWalkable(map.OrangeHq, halfHq.X, halfHq.Y));
            var fromPlayer = GroundDistanceField.From(terrain, CellAt(terrain, map.PlayerHq));
            var fromOrange = GroundDistanceField.From(terrain, CellAt(terrain, map.OrangeHq));
            Assert.True(fromPlayer.IsReachable(CellAt(terrain, map.OrangeHq)));
            foreach (GeneratedCluster cluster in map.Clusters)
            {
                foreach (Vector3 deposit in cluster.Deposits)
                {
                    int cell = CellAt(terrain, deposit);
                    Assert.True(fromPlayer.IsReachable(cell));
                    Assert.True(fromOrange.IsReachable(cell));
                }
            }

            Assert.True(map.Fairness!.Passed);
        }
    }

    [Theory]
    [InlineData(17)]
    [InlineData(4242)]
    [InlineData(12345)]
    public void ChokepointBiasNarrowsTheWidestRouteBetweenHqs(int seed)
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        MapSettings settings = TestMapSettings.Default with { ObstacleDensity = 55 };
        GeneratedMap spread = Generate(settings, seed, rules);
        GeneratedMap chokepoints = Generate(settings with { ObstacleBias = 100 }, seed, rules);

        Assert.True(WidestCrossingClearance(chokepoints) < WidestCrossingClearance(spread));
    }

    [Fact]
    public void SameSeedAndSettingsGiveTheSameObstacles()
    {
        MapGenerationRules rules = TestMapRules.Shipped();
        MapSettings settings = TestMapSettings.Default with { ObstacleDensity = 55, ObstacleBias = 100 };
        GeneratedMap first = Generate(settings, 12345, rules);
        GeneratedMap second = Generate(settings, 12345, rules);

        Assert.True(first.Obstacles.Count > 0);
        Assert.Equal(first.Obstacles.ToArray(), second.Obstacles.ToArray());
        Assert.Equal(BlockedCells(first.Terrain), BlockedCells(second.Terrain));
        Assert.Equal(GoldenObstacleFingerprint, first.Fingerprint);
    }

    private const string GoldenObstacleFingerprint = "100678C407693F1A";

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
        (int X, int Z)[] steps = { (-1, 0), (1, 0), (0, -1), (0, 1) };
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

            foreach ((int X, int Z) step in steps)
            {
                int x = terrain.XOf(cell) + step.X;
                int z = terrain.ZOf(cell) + step.Z;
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
                bool inMiddle = Math.Abs(Vector3.Dot(terrain.CellCenter(next) - midpoint, axis)) <= centralBand;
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
        Assert.True(result.Succeeded, $"{settings}, seed {seed}: {result.FailureReason}");
        return result.Map!;
    }

    private static int[] BlockedCells(MapTerrain terrain)
        => Enumerable.Range(0, terrain.CellCount).Where(terrain.IsBlocked).ToArray();

    private static int CellAt(MapTerrain terrain, Vector3 position)
    {
        Assert.True(terrain.TryWorldToCell(position, out int x, out int z));
        return terrain.Index(x, z);
    }
}
