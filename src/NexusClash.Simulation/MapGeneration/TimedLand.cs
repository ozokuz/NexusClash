using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Generator stages for Maps with timed ground (<see cref="TimedLandRecord"/>). The sites of the HQs come first, chosen on level ground as on any Flat Map. Each gets a hill, there is one in the middle and some more in between, and every hill
/// has a dry way to the middle, so that no HQ is ever cut off from another. Where more than one level closes, what lies beside the hills of the HQs, and all the other hills, stand one level lower. Each stage does nothing, and draws nothing at random, on every other Map.
/// </summary>
internal static class TimedLand
{
    /// <summary>How far an HQ may stand from the site its hill was made for, in metres: no more than it takes to get clear of a Ramp.</summary>
    private const float MostShift = 9f;

    /// <summary>How much dearer the worst ground is for a dry way than the best, so that the ways wind.</summary>
    private const int MostToll = 3;

    /// <summary>How often pockets are levelled into the ground round them: more often than on other Maps, as a dry way bends a lot.</summary>
    private const int MostPocketPasses = 8;

    private const int SmoothingPasses = 3;

    /// <summary>From how many choices of HQ sites the most even one is taken, where a Map keeps places for everybody.</summary>
    private const int MostSiteTries = 16;

    /// <summary>The same for islands, as all ways go through the middle there and nothing evens them out later, and with how much unevenness the search ends, in thousandths.</summary>
    private const int MostIslandTries = 64;
    private const int EvenEnough = 50;

    /// <summary>What makes sites with less room for islands worse than any with more.</summary>
    private const int LacksIsland = 1000;

    /// <summary>Ground that is at no place wider than twice this goes to the level beside it, as nobody could walk or build there.</summary>
    private const int NarrowCost = 2 * GroundDistanceField.StraightCost;

    public static bool TryShape(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        failure = MapFailure.None;
        if (draft.Rules.TimedLand?.Land is not TimedLandRecord land)
        {
            return true;
        }

        if (land.Islands is { SteadyRadius: > 0f } steady && !draft.Rules.Reserved.Any(rules => rules.IsClosed))
        {
            // Nothing will stand on the steady ones, and a Map of the last resort needs the room.
            land = land with { Islands = steady with { SteadyRadius = 0f } };
        }

        if (land.Channels is ChannelsRecord channels)
        {
            return ChannelLand.TryShape(draft, land, channels, random, out failure);
        }

        MapTerrain terrain = draft.Terrain;
        if (!TryPlanHqs(draft, land, random, out int[] hqs, out int middle, out failure))
        {
            return false;
        }

        if (land.Islands is IslandsRecord islands)
        {
            return BrokenLand.TryShape(draft, land, islands, hqs, middle, random, out failure);
        }

        double[] uneven = FillNoise.Make(random, terrain.CellsX, terrain.CellsZ, 6);
        bool[] hills = new bool[terrain.CellCount];
        foreach (int hq in hqs)
        {
            AddHill(terrain, hills, hq, land.HqHillRadius, land.UnevenPercent, uneven);
        }

        AddHill(terrain, hills, middle, land.MiddleHillRadius, land.UnevenPercent, uneven);
        int top = land.LevelMarks.Count;
        bool[] low = new bool[terrain.CellCount];
        AddMoreHills(terrain, low, land, random);
        if (top == 1)
        {
            hills = Both(hills, low);
        }

        double[] tolls = FillNoise.Make(random, terrain.CellsX, terrain.CellsZ, 9);
        bool[] ways = Joined(terrain, hills, cell => cell == middle, land.WayWidth, tolls);
        bool[] high = Both(hills, ways);
        int[] levels = new int[terrain.CellCount];
        if (top > 1)
        {
            foreach (int hq in hqs)
            {
                AddAprons(terrain, high, low, hq, land);
            }

            AddApronsForCutOff(terrain, high, low, land);
            bool[] lowWays = Joined(terrain, low, cell => high[cell], land.WayWidth, tolls);
            low = Both(low, lowWays);
            ways = Both(ways, lowWays);
        }

        for (int i = 0; i < levels.Length; i++)
        {
            levels[i] = high[i] ? top : low[i] ? top - 1 : 0;
        }

        Smooth(terrain, levels, top);
        for (int i = 0; i < levels.Length; i++)
        {
            terrain.SetLevel(i, levels[i]);
        }

        if (!MapElevation.TryJoinLevels(terrain, draft.Rules with { CliffEdgePerRamp = land.CliffEdgePerRamp }, random, MostPocketPasses, ramp => IsNearHq(terrain, hqs, ramp, draft.Rules.HqFlatClearance + 2f) || CutsInto(terrain, ways, ramp)))
        {
            failure = "The low ground is cut into parts no Ramp can join.";
            return false;
        }

        for (int i = 0; i < terrain.CellCount; i++)
        {
            if (terrain.LevelAt(i) < top)
            {
                terrain.SetMark(i, land.LevelMarks[terrain.LevelAt(i)]);
            }
        }

        draft.PlannedHqs = hqs;
        draft.DryWays = draft.Rules.TimedLand.Ever == 0 ? null : ways;
        return true;
    }

    /// <summary>
    /// Chooses the sites of the HQs on the bare ground, and the middle where the dry ways meet. Places for everybody
    /// need a middle about as far from every HQ, so a Map that keeps any tries a few sites and takes those with the
    /// most even ways.
    /// </summary>
    internal static bool TryPlanHqs(MapDraft draft, TimedLandRecord land, MapRandom random, out int[] hqs, out int middle, out MapFailure failure)
    {
        (hqs, middle) = ([], -1);
        failure = MapFailure.None;
        int leastUneven = int.MaxValue;
        MapGenerationRules rules = draft.Rules with { HqEdgeInset = SimMath.Max(draft.Rules.HqEdgeInset, land.HqHillRadius * 0.8f) };
        for (int tries = land.Islands != null ? MostIslandTries : draft.Rules.Reserved.Count > 0 ? MostSiteTries : 1; tries > 0 && (land.Islands == null || leastUneven > EvenEnough); tries--)
        {
            MapDraft level = new(draft.Settings, rules, draft.Terrain);
            if (!HqPlacement.TryPlace(level, random, out MapFailure problem))
            {
                failure = problem;
                continue;
            }

            int spot = MiddleOf(draft.Terrain, level.HqFields);
            int furthest = level.HqFields.Max(field => field.CostAt(spot));
            int uneven = (int)((furthest - level.HqFields.Min(field => field.CostAt(spot))) * 1000L / SimMath.Max(1, furthest));
            uneven += land.Islands is IslandsRecord islands ? BrokenLand.Lacks(draft.Terrain, land, islands, [.. level.HqCells], spot) * LacksIsland : 0;

            if (uneven < leastUneven)
            {
                leastUneven = uneven;
                (hqs, middle) = ([.. level.HqCells], spot);
            }
        }

        failure = hqs.Length > 0 ? MapFailure.None : failure;
        return hqs.Length > 0;
    }

    /// <summary>True when the Ramp would lie on a dry way, which is hardly wider than it is long.</summary>
    private static bool CutsInto(MapTerrain terrain, bool[] ways, MapRamp ramp)
    {
        for (int z = ramp.MinZ; z < ramp.MinZ + ramp.SizeZ; z++)
        {
            for (int x = ramp.MinX; x < ramp.MinX + ramp.SizeX; x++)
            {
                if (ways[terrain.Index(x, z)])
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsNearHq(MapTerrain terrain, int[] hqs, MapRamp ramp, float distance) => Array.Exists(hqs, hq =>
    {
        float x = SimMath.Max(0, SimMath.Max(ramp.MinX - terrain.XOf(hq), terrain.XOf(hq) - (ramp.MinX + ramp.SizeX - 1)));
        float z = SimMath.Max(0, SimMath.Max(ramp.MinZ - terrain.ZOf(hq), terrain.ZOf(hq) - (ramp.MinZ + ramp.SizeZ - 1)));
        return ((x * x) + (z * z)) * MapTerrain.CellSize * MapTerrain.CellSize < distance * distance;
    });

    /// <summary>Puts each HQ on the hill that was made for it, as near to where it was planned as level ground lets it.</summary>
    public static bool TryPlaceHqs(MapDraft draft, int[] planned, out MapFailure failure)
    {
        MapTerrain terrain = draft.Terrain;
        int clear = (int)(draft.Rules.HqFlatClearance / MapTerrain.CellSize * GroundDistanceField.StraightCost);
        int[] sites = new int[planned.Length];
        for (int i = 0; i < planned.Length; i++)
        {
            Vector3 at = terrain.CellCenter(planned[i]);
            float nearest = MostShift * MostShift;
            sites[i] = -1;
            for (int cell = 0; cell < terrain.CellCount; cell++)
            {
                float away = SimMath.DistanceSquared(at, terrain.CellCenter(cell));
                if (away < nearest && terrain.IsWalkable(cell) && terrain.MarkAt(cell) == 0 && terrain.FlatDistanceCost(cell) >= clear)
                {
                    nearest = away;
                    sites[i] = cell;
                }
            }

            if (sites[i] < 0)
            {
                failure = "An HQ has no room on its hill.";
                return false;
            }
        }

        draft.SetHqs(sites);
        failure = MapFailure.None;
        return true;
    }

    /// <summary>Sinks the ground round the Deposits that only a Storm lays dry, but for what is kept free for something else.</summary>
    public static bool TrySink(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        failure = MapFailure.None;
        if (draft.Rules.TimedLand?.Land is not { DeepMark: > 0 } land)
        {
            return true;
        }

        MapTerrain terrain = draft.Terrain;
        foreach (Vector3 deposit in draft.Clusters.Where(cluster => cluster.IsDeep).SelectMany(cluster => cluster.Deposits))
        {
            for (int cell = 0; cell < terrain.CellCount; cell++)
            {
                Vector3 centre = terrain.CellCenter(cell);
                if (terrain.LevelAt(cell) == 0 && terrain.IsWalkable(cell) && !draft.Reserved.Any(place => place.Overlaps(centre, MapTerrain.CellSize, MapTerrain.CellSize)) && !terrain.IsNearRamp(centre, 0.5f, 0.5f, draft.Rules.RampSpacing)
                    && new Vector2(centre.X - deposit.X, centre.Z - deposit.Z).LengthSquared() <= land.DeepRadius * land.DeepRadius)
                {
                    terrain.SetMark(cell, land.DeepMark);
                }
            }
        }

        return true;
    }

    /// <summary>The open cell from which the furthest HQ is nearest.</summary>
    private static int MiddleOf(MapTerrain terrain, IReadOnlyList<GroundDistanceField> fromHqs)
    {
        int best = -1;
        int bestCost = int.MaxValue;
        for (int cell = 0; cell < terrain.CellCount; cell++)
        {
            int furthest = terrain.IsWalkable(cell) ? fromHqs.Max(field => field.CostAt(cell)) : int.MaxValue;
            if (furthest < bestCost)
            {
                bestCost = furthest;
                best = cell;
            }
        }

        return best;
    }

    private static void AddHill(MapTerrain terrain, bool[] hills, int middle, float radius, int unevenPercent, double[] uneven)
    {
        Vector3 at = terrain.CellCenter(middle);
        for (int cell = 0; cell < hills.Length; cell++)
        {
            double reach = radius * (1.0 + (((uneven[cell] * 2.0) - 1.0) * unevenPercent / 100.0));
            hills[cell] |= terrain.IsWalkable(cell) && SimMath.DistanceSquared(at, terrain.CellCenter(cell)) <= reach * reach;
        }
    }

    /// <summary>Raises the highest parts of a soft random field, those that are wide enough.</summary>
    private static void AddMoreHills(MapTerrain terrain, bool[] hills, TimedLandRecord land, MapRandom random)
    {
        double[] field = FillNoise.Make(random, terrain.CellsX, terrain.CellsZ, SimMath.Max(4, (int)land.HillSize));
        int[] open = [.. Enumerable.Range(0, terrain.CellCount).Where(cell => terrain.IsWalkable(cell))];
        int count = open.Length * land.HillPercent / 100;
        bool[] high = new bool[terrain.CellCount];
        foreach (int cell in open.OrderByDescending(cell => field[cell]).ThenBy(cell => cell).Take(count))
        {
            high[cell] = true;
        }

        high = MapElevation.Open(terrain, high, (int)(land.WayWidth * 0.5f * GroundDistanceField.StraightCost));
        for (int i = 0; i < hills.Length; i++)
        {
            hills[i] |= high[i];
        }
    }

    private static bool[] Both(bool[] one, bool[] other) => [.. one.Zip(other, (isOne, isOther) => isOne || isOther)];

    /// <summary>Lays ground one level below the hill of <paramref name="hq"/> beside it, on the two sides with the most low ground, so that Ramps have room there.</summary>
    private static void AddAprons(MapTerrain terrain, bool[] high, bool[] low, int hq, TimedLandRecord land)
    {
        const int directions = 16;
        Vector3 from = terrain.CellCenter(hq);
        (float X, float Z)[] ways = [.. Enumerable.Range(0, directions).Select(i => ((float)SimMath.Cos(i * 2.0 * SimMath.Pi / directions), (float)SimMath.Sin(i * 2.0 * SimMath.Pi / directions)))];
        int[] room = [.. ways.Select(way => OpenCells(terrain, high, from + (new Vector3(way.X, 0f, way.Z) * (land.HqHillRadius + land.ApronRadius)), land.ApronRadius))];
        int first = Array.IndexOf(room, room.Max());
        int[] across = [.. Enumerable.Range(0, directions).Where(i => SimMath.Min((i - first + directions) % directions, (first - i + directions) % directions) >= directions / 4)];
        foreach (int i in new[] { first, across.MaxBy(i => room[i]) })
        {
            AddApron(terrain, low, from + (new Vector3(ways[i].X, 0f, ways[i].Z) * (land.HqHillRadius + 2f)), land.ApronRadius);
        }
    }

    /// <summary>Lays such ground for every part of the low ground that has none yet, where it has the most room beside the high ground.</summary>
    private static void AddApronsForCutOff(MapTerrain terrain, bool[] high, bool[] low, TimedLandRecord land)
    {
        bool[] open = [.. high.Select((isHigh, cell) => !isHigh && terrain.IsWalkable(cell))];
        int[] toHigh = ChamferDistance.From(terrain.CellsX, terrain.CellsZ, cell => high[cell], borderIsSource: false);
        bool[] seen = new bool[open.Length];
        for (int cell = 0; cell < open.Length; cell++)
        {
            if (!open[cell] || seen[cell])
            {
                continue;
            }

            List<int> part = HillOf(terrain, open, cell, seen);
            if (part.Count < land.ApronRadius * land.ApronRadius || part.Exists(each => low[each] && toHigh[each] <= GroundDistanceField.DiagonalCost))
            {
                continue;
            }

            int[] beside = [.. part.Where(each => toHigh[each] <= GroundDistanceField.DiagonalCost)];
            if (beside.Length > 0)
            {
                // Every fourth is near enough, and a quarter of the work.
                AddApron(terrain, low, terrain.CellCenter(beside.Where((_, i) => i % 4 == 0).MaxBy(each => OpenCells(terrain, high, terrain.CellCenter(each), land.ApronRadius))), land.ApronRadius);
            }
        }
    }

    private static void AddApron(MapTerrain terrain, bool[] low, Vector3 at, float radius)
    {
        for (int cell = 0; cell < low.Length; cell++)
        {
            low[cell] |= terrain.IsWalkable(cell) && SimMath.DistanceSquared(at, terrain.CellCenter(cell)) <= radius * radius;
        }
    }

    private static int OpenCells(MapTerrain terrain, bool[] high, Vector3 at, float radius)
    {
        int count = 0;
        for (float z = at.Z - radius; z <= at.Z + radius; z += MapTerrain.CellSize)
        {
            for (float x = at.X - radius; x <= at.X + radius; x += MapTerrain.CellSize)
            {
                count += terrain.TryWorldToCell(new Vector3(x, 0f, z), out int cellX, out int cellZ) && terrain.Index(cellX, cellZ) is int cell && terrain.IsWalkable(cell) && !high[cell] ? 1 : 0;
            }
        }

        return count;
    }

    /// <summary>The dry ways from each of <paramref name="hills"/> to the nearest cell that <paramref name="isGoal"/> holds for, over what is dry already where that is shorter.</summary>
    internal static bool[] Joined(MapTerrain terrain, bool[] hills, Func<int, bool> isGoal, float width, double[] tolls)
    {
        int[] to = new int[terrain.CellCount];
        bool[] done = new bool[terrain.CellCount];
        PriorityQueue<int, (long Cost, int Cell)> open = new();
        long[] cost = new long[terrain.CellCount];
        Array.Fill(cost, long.MaxValue);
        for (int cell = 0; cell < cost.Length; cell++)
        {
            if (isGoal(cell))
            {
                cost[cell] = 0;
                to[cell] = -1;
                open.Enqueue(cell, (0, cell));
            }
        }

        while (open.TryDequeue(out int cell, out _))
        {
            if (done[cell])
            {
                continue;
            }

            done[cell] = true;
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
                    int step = dx != 0 && dz != 0 ? GroundDistanceField.DiagonalCost : GroundDistanceField.StraightCost;
                    long through = cost[cell] + (hills[next] ? step : (long)(step * (1.0 + (tolls[next] * MostToll))));
                    if (through < cost[next])
                    {
                        cost[next] = through;
                        to[next] = cell;
                        open.Enqueue(next, (through, next));
                    }
                }
            }
        }

        bool[] seen = new bool[terrain.CellCount];
        List<int> way = [];
        for (int cell = 0; cell < hills.Length; cell++)
        {
            if (!hills[cell] || seen[cell] || !done[cell])
            {
                continue;
            }

            // The nearest cell of the hill leads the way.
            int nearest = cell;
            foreach (int each in HillOf(terrain, hills, cell, seen))
            {
                nearest = cost[each] < cost[nearest] ? each : nearest;
            }

            for (int at = nearest; at >= 0; at = to[at])
            {
                way.Add(at);
            }
        }

        bool[] isWay = new bool[terrain.CellCount];
        foreach (int cell in way)
        {
            isWay[cell] = true;
        }

        int[] away = ChamferDistance.From(terrain.CellsX, terrain.CellsZ, cell => isWay[cell], borderIsSource: false);
        return [.. hills.Select((isHill, cell) => terrain.IsWalkable(cell) && !isHill && away[cell] <= width * 0.5f * GroundDistanceField.StraightCost)];
    }

    /// <summary>The cells of the hill that <paramref name="first"/> is part of.</summary>
    private static List<int> HillOf(MapTerrain terrain, bool[] hills, int first, bool[] seen)
    {
        List<int> cells = [first];
        seen[first] = true;
        for (int i = 0; i < cells.Count; i++)
        {
            int x = terrain.XOf(cells[i]);
            int z = terrain.ZOf(cells[i]);
            foreach ((int nx, int nz) in new[] { (x - 1, z), (x + 1, z), (x, z - 1), (x, z + 1) })
            {
                if (terrain.InGrid(nx, nz) && terrain.Index(nx, nz) is int next && hills[next] && !seen[next])
                {
                    seen[next] = true;
                    cells.Add(next);
                }
            }
        }

        return cells;
    }

    /// <summary>Gives every bit of a level that is too narrow to walk on to the level whose wide ground is nearest.</summary>
    private static void Smooth(MapTerrain terrain, int[] levels, int top)
    {
        for (int pass = 0; pass < SmoothingPasses; pass++)
        {
            int[] nearest = new int[levels.Length];
            Array.Fill(nearest, int.MaxValue);
            int[] smooth = [.. levels];
            for (int level = top; level >= 0; level--)
            {
                bool[] wide = MapElevation.Open(terrain, [.. levels.Select((each, cell) => each == level && terrain.IsWalkable(cell))], NarrowCost);
                int[] away = ChamferDistance.From(terrain.CellsX, terrain.CellsZ, cell => wide[cell], borderIsSource: false);
                for (int i = 0; i < smooth.Length; i++)
                {
                    if (away[i] < nearest[i])
                    {
                        nearest[i] = away[i];
                        smooth[i] = level;
                    }
                }
            }

            smooth.CopyTo(levels, 0);
        }
    }
}
