using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// The generator stage for Maps with channels (<see cref="ChannelsRecord"/>). The sites of the HQs come first, then a channel through the middle where it keeps furthest from every HQ, then one past each HQ across its way to the
/// middle. Each winds from edge to edge. Last come the dry ways, which no channel ever closes, so that no HQ is cut off from another.
/// </summary>
internal static class ChannelLand
{
    private const int Directions = 24;

    /// <summary>How much dearer the worst ground is for a channel than the best, so that it winds.</summary>
    private const double MostToll = 4.0;

    /// <summary>How far apart two channels stay where they can, in metres, and how much dearer ground nearer than that is.</summary>
    private const float Apart = 8f;
    private const int NearToll = 12;

    /// <summary>How uneven the banks are, in percent of half the width.</summary>
    private const int UnevenPercent = 35;

    public static bool TryShape(MapDraft draft, TimedLandRecord land, ChannelsRecord channels, MapRandom random, out MapFailure failure)
    {
        MapTerrain terrain = draft.Terrain;
        if (!TimedLand.TryPlanHqs(draft, land, random, out int[] hqs, out int middle, out failure))
        {
            return false;
        }

        double[] tolls = FillNoise.Make(random, terrain.CellsX, terrain.CellsZ, 9);
        double[] banks = FillNoise.Make(random, terrain.CellsX, terrain.CellsZ, 4);
        float half = channels.Width * 0.5f;
        bool[] dry = new bool[terrain.CellCount];
        foreach (int hq in hqs)
        {
            AddRound(terrain, dry, hq, land.HqHillRadius);
        }

        bool[] shut = new bool[terrain.CellCount];
        foreach (int hq in hqs)
        {
            AddRound(terrain, shut, hq, land.HqHillRadius + half);
        }

        int[] marks = new int[terrain.CellCount];
        Vector3 heart = terrain.CellCenter(middle);
        double turn = Enumerable.Range(0, Directions).Select(i => i * SimMath.Pi / Directions).MaxBy(angle => hqs.Min(hq => AsideOf(terrain.CellCenter(hq) - heart, SimMath.Direction(angle))));
        if (!TryDig(terrain, marks, shut, middle, SimMath.Direction(turn), ChannelsRecord.Middle, half, tolls, banks))
        {
            failure = "The channel in the middle has no way to the edges.";
            return false;
        }

        for (int side = 0; side < hqs.Length && !channels.MiddleOnly; side++)
        {
            Vector3 home = terrain.CellCenter(hqs[side]);
            Vector3 toMiddle = SimMath.Normalize((heart - home) with { Y = 0f });
            int spot = NearestOpen(terrain, shut, home + (toMiddle * channels.FromHq));
            if (!TryDig(terrain, marks, shut, spot, new Vector3(-toMiddle.Z, 0f, toMiddle.X), ChannelsRecord.Middle + 1 + side, half, tolls, banks))
            {
                failure = "The channel beside an HQ has no way to the edges.";
                return false;
            }
        }

        AddRound(terrain, dry, middle, land.MiddleHillRadius);
        bool[] ways = TimedLand.Joined(terrain, dry, cell => cell == middle, land.WayWidth, tolls);
        for (int cell = 0; cell < marks.Length; cell++)
        {
            if (marks[cell] != 0 && !dry[cell] && !ways[cell])
            {
                terrain.SetMark(cell, marks[cell]);
            }
        }

        draft.PlannedHqs = hqs;
        draft.DryWays = ways;
        return true;
    }

    private static void AddRound(MapTerrain terrain, bool[] cells, int middle, float radius)
    {
        Vector3 at = terrain.CellCenter(middle);
        for (int cell = 0; cell < cells.Length; cell++)
        {
            cells[cell] |= terrain.IsWalkable(cell) && SimMath.DistanceSquared(at, terrain.CellCenter(cell)) <= radius * radius;
        }
    }

    private static float AsideOf(Vector3 from, Vector3 along) => SimMath.Abs((from.X * along.Z) - (from.Z * along.X));

    private static int NearestOpen(MapTerrain terrain, bool[] shut, Vector3 place) =>
        Enumerable.Range(0, terrain.CellCount).Where(cell => terrain.IsWalkable(cell) && !shut[cell]).MinBy(cell => SimMath.DistanceSquared(place, terrain.CellCenter(cell)));

    /// <summary>Digs one channel through <paramref name="spot"/> to the edge on both sides, as near to <paramref name="along"/> as the ground lets it.</summary>
    private static bool TryDig(MapTerrain terrain, int[] marks, bool[] shut, int spot, Vector3 along, int mark, float half, double[] tolls, double[] banks)
    {
        int[] toOthers = ChamferDistance.From(terrain.CellsX, terrain.CellsZ, cell => marks[cell] != 0, borderIsSource: false);
        int near = (int)((Apart + half) / MapTerrain.CellSize * GroundDistanceField.StraightCost);
        bool[] line = new bool[terrain.CellCount];
        foreach (Vector3 way in new[] { along, -along })
        {
            if (Find(terrain, spot, EdgeCell(terrain, shut, spot, way), cell => shut[cell] ? -1 : 1.0 + (tolls[cell] * MostToll) + (toOthers[cell] < near ? NearToll : 0)) is not List<int> cells)
            {
                return false;
            }

            cells.ForEach(cell => line[cell] = true);
        }

        int[] away = ChamferDistance.From(terrain.CellsX, terrain.CellsZ, cell => line[cell], borderIsSource: false);
        for (int cell = 0; cell < marks.Length; cell++)
        {
            double reach = half * (1.0 + (((banks[cell] * 2.0) - 1.0) * UnevenPercent / 100.0)) / MapTerrain.CellSize * GroundDistanceField.StraightCost;
            if (marks[cell] == 0 && terrain.IsWalkable(cell) && away[cell] <= reach)
            {
                marks[cell] = mark;
            }
        }

        return true;
    }

    /// <summary>The last open cell on the straight line from <paramref name="spot"/>.</summary>
    private static int EdgeCell(MapTerrain terrain, bool[] shut, int spot, Vector3 way)
    {
        Vector3 from = terrain.CellCenter(spot);
        int last = spot;
        for (float metres = 0f; terrain.TryWorldToCell(from + (way * metres), out int x, out int z); metres += MapTerrain.CellSize * 0.5f)
        {
            last = terrain.IsWalkable(x, z) && !shut[terrain.Index(x, z)] ? terrain.Index(x, z) : last;
        }

        return last;
    }

    /// <summary>The cheapest way from one cell to another, where a cell costs what <paramref name="toll"/> says and less than 0 is shut; null when there is none.</summary>
    private static List<int>? Find(MapTerrain terrain, int from, int to, Func<int, double> toll)
    {
        long[] cost = new long[terrain.CellCount];
        int[] before = new int[terrain.CellCount];
        Array.Fill(cost, long.MaxValue);
        PriorityQueue<int, (long Cost, int Cell)> open = new();
        cost[from] = 0;
        before[from] = -1;
        open.Enqueue(from, (0, from));
        while (open.TryDequeue(out int cell, out (long Cost, int) at))
        {
            if (cell == to)
            {
                List<int> way = [];
                for (int step = to; step >= 0; step = before[step])
                {
                    way.Add(step);
                }

                return way;
            }

            if (at.Cost > cost[cell])
            {
                continue;
            }

            int x = terrain.XOf(cell);
            int z = terrain.ZOf(cell);
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx == 0 && dz == 0) || !terrain.IsWalkable(x + dx, z + dz))
                    {
                        continue;
                    }

                    int next = terrain.Index(x + dx, z + dz);
                    if (toll(next) < 0)
                    {
                        continue;
                    }

                    long through = cost[cell] + (long)(toll(next) * (dx != 0 && dz != 0 ? GroundDistanceField.DiagonalCost : GroundDistanceField.StraightCost));
                    if (through < cost[next])
                    {
                        (cost[next], before[next]) = (through, cell);
                        open.Enqueue(next, (through, next));
                    }
                }
            }
        }

        return null;
    }
}
