using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// The generator stage for Maps with channels (<see cref="ChannelsRecord"/>). The sites of the HQs come first, then a channel through the middle where it keeps furthest from every HQ, then one past each HQ across its way to the
/// middle, about equally long for all. Last come the dry ways, which no channel ever closes, so that no HQ is cut off from another. Of a few such draws it keeps the one that takes about as much from every HQ.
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

    /// <summary>From how many draws of the channels the one that is most alike for all HQs is taken, and with how much unevenness the search ends. A Map whose best draw is more uneven than <see cref="MostUneven"/> is none.</summary>
    private const int MostDraws = 20;
    private const float EvenEnough = 5f;
    private const float MostUneven = 15f;

    /// <summary>How many metres longer the own channel of an HQ gets in the next draw for each percent of its ground that it lost less than the others, and by which share of its length it may change at most.</summary>
    private const float MetresPerPercent = 4f;
    private const float MostLonger = 0.5f;

    /// <summary>How far round an HQ the ground counts that lava takes from it, in metres.</summary>
    private const float HomeRadius = 45f;

    public static bool TryShape(MapDraft draft, TimedLandRecord land, ChannelsRecord channels, MapRandom random, out MapFailure failure)
    {
        if (!TimedLand.TryPlanHqs(draft, land, random, out int[] hqs, out int middle, out failure))
        {
            return false;
        }

        (int[] Marks, bool[] Ways)? best = null;
        float leastUneven = float.PositiveInfinity;
        float[] lengths = [.. hqs.Select(_ => channels.OwnLength)];
        for (int i = 0; i < MostDraws && leastUneven > EvenEnough; i++)
        {
            if (TryDraw(draft.Terrain, land, channels, lengths, hqs, middle, random, out int[] marks, out bool[] ways))
            {
                Mark(draft.Terrain, marks);
                float uneven = UnevennessOf(draft.Terrain, hqs, middle, out float[] shares);
                if (uneven < leastUneven)
                {
                    (best, leastUneven) = ((marks, ways), uneven);
                }

                // With three Sides the channel in the middle passes two HQs nearer than the third.
                for (int side = 0; side < hqs.Length; side++)
                {
                    float longer = lengths[side] + ((shares.Average() - shares[side]) * MetresPerPercent);
                    lengths[side] = SimMath.Clamp(longer, channels.OwnLength * (1f - MostLonger), channels.OwnLength * (1f + MostLonger));
                }
            }
        }

        Mark(draft.Terrain, best?.Marks ?? new int[draft.Terrain.CellCount]);
        if (best is not (_, bool[] dryWays))
        {
            failure = "A channel has no way past the HQs.";
            return false;
        }

        if (leastUneven > MostUneven)
        {
            failure = "The channels take more from one HQ than from another.";
            return false;
        }

        draft.PlannedHqs = hqs;
        draft.DryWays = dryWays;
        draft.DryMiddle = new bool[draft.Terrain.CellCount];
        AddRound(draft.Terrain, draft.DryMiddle, middle, land.MiddleHillRadius);
        return true;
    }

    private static void Mark(MapTerrain terrain, int[] marks)
    {
        for (int cell = 0; cell < marks.Length; cell++)
        {
            terrain.SetMark(cell, marks[cell]);
        }
    }

    /// <summary>
    /// How much more one HQ loses than another while all channels are closed: the difference in metres of the detours to the middle, and that in percent of the ground near the HQs which is closed.
    /// </summary>
    /// <param name="shares">How many percent of the ground near each HQ are closed.</param>
    private static float UnevennessOf(MapTerrain terrain, int[] hqs, int middle, out float[] shares)
    {
        MapTerrain closed = terrain.While(TimedLandRecord.EveryMark);
        List<float> detours = [];
        List<float> taken = [];
        foreach (int hq in hqs)
        {
            float WayOn(MapTerrain ground) => GroundDistanceField.From(ground, hq).ApproachMeters(terrain.CellCenter(middle), Vector2.One, MapTerrain.CellSize);
            detours.Add(WayOn(closed) - WayOn(terrain));
            int[] near = [.. Enumerable.Range(0, terrain.CellCount).Where(cell => terrain.IsWalkable(cell) && SimMath.DistanceSquared(terrain.CellCenter(hq), terrain.CellCenter(cell)) <= HomeRadius * HomeRadius)];
            taken.Add(near.Count(cell => terrain.MarkAt(cell) != 0) * 100f / near.Length);
        }

        shares = [.. taken];
        return detours.Max() - detours.Min() + shares.Max() - shares.Min();
    }

    /// <summary>Draws all channels and the dry ways between them once: the mark of each cell, 0 on dry ground.</summary>
    private static bool TryDraw(MapTerrain terrain, TimedLandRecord land, ChannelsRecord channels, float[] lengths, int[] hqs, int middle, MapRandom random, out int[] marks, out bool[] ways)
    {
        double[] tolls = FillNoise.Make(random, terrain.CellsX, terrain.CellsZ, 9);
        double[] banks = FillNoise.Make(random, terrain.CellsX, terrain.CellsZ, 4);
        float half = channels.Width * 0.5f;
        bool[] dry = new bool[terrain.CellCount];
        bool[] shut = new bool[terrain.CellCount];
        foreach (int hq in hqs)
        {
            AddRound(terrain, dry, hq, land.HqHillRadius);
            AddRound(terrain, shut, hq, land.HqHillRadius + half);
        }

        (marks, ways) = (new int[terrain.CellCount], []);
        Vector3 heart = terrain.CellCenter(middle);
        double turn = Enumerable.Range(0, Directions).Select(i => i * SimMath.Pi / Directions).MaxBy(angle => hqs.Min(hq => AsideOf(terrain.CellCenter(hq) - heart, SimMath.Direction(angle))));
        if (!TryDig(terrain, marks, shut, middle, SimMath.Direction(turn), ChannelsRecord.Middle, half, float.PositiveInfinity, tolls, banks))
        {
            return false;
        }

        for (int side = 0; side < hqs.Length && !channels.MiddleOnly; side++)
        {
            Vector3 home = terrain.CellCenter(hqs[side]);
            Vector3 toMiddle = SimMath.Normalize((heart - home) with { Y = 0f });
            int spot = NearestOpen(terrain, shut, home + (toMiddle * channels.FromHq));
            if (!TryDig(terrain, marks, shut, spot, new Vector3(-toMiddle.Z, 0f, toMiddle.X), ChannelsRecord.Middle + 1 + side, half, lengths[side], tolls, banks))
            {
                return false;
            }
        }

        AddRound(terrain, dry, middle, land.MiddleHillRadius);
        ways = TimedLand.Joined(terrain, dry, cell => cell == middle, land.WayWidth, tolls);
        for (int cell = 0; cell < marks.Length; cell++)
        {
            marks[cell] = dry[cell] || ways[cell] ? 0 : marks[cell];
        }

        return true;
    }

    /// <summary>
    /// The stage after the places are taken: channels part round the closed places that everybody shares. Those must lie near the middle to be fair, where the channel in the middle runs, and there is no other room for them.
    /// </summary>
    public static bool TryPart(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        failure = MapFailure.None;
        foreach (ReservedPlace place in draft.Rules.TimedLand is { Burns: true } ? draft.Reserved.Where(place => place.WayRound > 0f && place.Sharing == PlaceSharing.Everyone) : [])
        {
            draft.Terrain.CellRange(place.Position, (place.Size.X * 0.5f) + place.WayRound, (place.Size.Y * 0.5f) + place.WayRound, out int minX, out int maxX, out int minZ, out int maxZ);
            for (int z = SimMath.Max(0, minZ); z <= SimMath.Min(maxZ, draft.Terrain.CellsZ - 1); z++)
            {
                for (int x = SimMath.Max(0, minX); x <= SimMath.Min(maxX, draft.Terrain.CellsX - 1); x++)
                {
                    draft.Terrain.SetMark(draft.Terrain.Index(x, z), 0);
                }
            }
        }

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

    /// <summary>Digs one channel through <paramref name="spot"/>, as near to <paramref name="along"/> as the ground lets it, as far on one side as on the other until it is <paramref name="length"/> metres long. Where an edge is nearer it goes further on the other side.</summary>
    private static bool TryDig(MapTerrain terrain, int[] marks, bool[] shut, int spot, Vector3 along, int mark, float half, float length, double[] tolls, double[] banks)
    {
        int[] toOthers = ChamferDistance.From(terrain.CellsX, terrain.CellsZ, cell => marks[cell] != 0, borderIsSource: false);
        int near = (int)((Apart + half) / MapTerrain.CellSize * GroundDistanceField.StraightCost);
        List<List<int>> arms = [];
        foreach (Vector3 way in new[] { along, -along })
        {
            if (Find(terrain, spot, EdgeCell(terrain, shut, spot, way), cell => shut[cell] ? -1 : 1.0 + (tolls[cell] * MostToll) + (toOthers[cell] < near ? NearToll : 0)) is not List<int> cells)
            {
                return false;
            }

            cells.Reverse();
            arms.Add(cells);
        }

        bool[] line = new bool[terrain.CellCount];
        float[] reaches = [.. arms.Select(arm => arm.Zip(arm.Skip(1), (from, to) => StepLength(terrain, from, to)).Sum())];
        for (int i = 0; i < arms.Count; i++)
        {
            float most = SimMath.Max(length * 0.5f, length - reaches[1 - i]);
            float gone = 0f;
            for (int step = 0; step < arms[i].Count && gone <= most; step++)
            {
                line[arms[i][step]] = true;
                gone += step + 1 < arms[i].Count ? StepLength(terrain, arms[i][step], arms[i][step + 1]) : 0f;
            }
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

    private static float StepLength(MapTerrain terrain, int from, int to) => terrain.XOf(from) != terrain.XOf(to) && terrain.ZOf(from) != terrain.ZOf(to) ? MapTerrain.CellSize * 1.4f : MapTerrain.CellSize;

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
