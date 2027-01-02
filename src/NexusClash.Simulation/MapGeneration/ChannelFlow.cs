using System;
using System.Linq;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// How what fills a channel runs along it, from the end that is nearer to an edge of the Map to the other. It follows from the Map, so it is no state.
/// </summary>
public sealed class ChannelFlow
{
    /// <summary>How much dearer a step beside the channel is, so that what runs in it follows its bends but gets across a dry way.</summary>
    private const int BesideToll = 3;

    private readonly float[] _shares;
    private readonly float[] _metres = new float[MapTerrain.MostMarks + 1];

    public ChannelFlow(MapTerrain terrain)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        _shares = new float[terrain.CellCount];
        for (int mark = 1; mark <= MapTerrain.MostMarks; mark++)
        {
            int[] own = [.. Enumerable.Range(0, terrain.CellCount).Where(cell => terrain.MarkAt(cell) == mark)];
            if (own.Length == 0)
            {
                continue;
            }

            // The farthest place from anywhere in it is one end, and the farthest from that the other.
            int one = FarthestOf(own, CostsFrom(terrain, mark, own[0]));
            int other = FarthestOf(own, CostsFrom(terrain, mark, one));
            int[] costs = CostsFrom(terrain, mark, ToEdge(terrain, one) <= ToEdge(terrain, other) ? one : other);
            int most = SimMath.Max(1, own.Max(cell => costs[cell]));
            foreach (int cell in own)
            {
                _shares[cell] = costs[cell] / (float)most;
            }

            _metres[mark] = most * MapTerrain.CellSize / GroundDistanceField.StraightCost;
        }
    }

    /// <summary>After which share of the time that a channel takes to fill it has reached <paramref name="cell"/>: 0 at once, 1 last. 0 for dry ground.</summary>
    public float ShareAt(int cell) => _shares[cell];

    /// <summary>How long the channel with <paramref name="mark"/> is, in metres; 0 where there is none.</summary>
    public float LengthOf(int mark) => _metres[mark];

    private static int FarthestOf(int[] own, int[] costs) => own.MaxBy(cell => costs[cell]);

    private static int ToEdge(MapTerrain terrain, int cell) =>
        SimMath.Min(SimMath.Min(terrain.XOf(cell), terrain.CellsX - 1 - terrain.XOf(cell)), SimMath.Min(terrain.ZOf(cell), terrain.CellsZ - 1 - terrain.ZOf(cell)));

    private static int[] CostsFrom(MapTerrain terrain, int mark, int source)
    {
        int[] costs = new int[terrain.CellCount];
        Array.Fill(costs, int.MaxValue);
        costs[source] = 0;
        CostBuckets open = new(GroundDistanceField.DiagonalCost * BesideToll);
        open.Enqueue(source, 0);
        while (open.TryDequeue(out int cell, out int cost))
        {
            if (cost != costs[cell])
            {
                continue;
            }

            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    (int x, int z) = (terrain.XOf(cell) + dx, terrain.ZOf(cell) + dz);
                    if ((dx == 0 && dz == 0) || !terrain.InGrid(x, z))
                    {
                        continue;
                    }

                    int next = terrain.Index(x, z);
                    int step = (dx != 0 && dz != 0 ? GroundDistanceField.DiagonalCost : GroundDistanceField.StraightCost) * (terrain.MarkAt(next) == mark ? 1 : BesideToll);
                    if (cost + step < costs[next])
                    {
                        costs[next] = cost + step;
                        open.Enqueue(next, cost + step);
                    }
                }
            }
        }

        return costs;
    }
}
