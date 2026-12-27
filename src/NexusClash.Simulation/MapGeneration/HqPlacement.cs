using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Generator stage that places one HQ per Side. Two HQs go at roughly the two points furthest apart
/// by ground path, inset from the edge: a double sweep finds the farthest pair, then each end is re-picked
/// at random among cells nearly as far, so HQs don't always sit in the same spots. The sweep
/// starts from a candidate drawn from the seed. The HQs go out in player order: the first player
/// (the Player, or the LAN Host) gets the end picked last, and the second player (Orange, or the
/// LAN Guest) the other end. Each side's camera starts facing the Map centre from its own HQ, so
/// neither side needs a particular corner. An HQ stands on level ground at
/// least <see cref="MapGenerationRules.HqFlatClearance"/> from any Cliff or Ramp. On an elevated Map
/// "far apart" also caps the ground path at a multiple of the straight-line distance, so the HQs
/// can't face each other across a Cliff just because the way round is long. Three or four HQs are
/// spread out by <see cref="MultiHqPlacement"/>.
/// </summary>
public static class HqPlacement
{
    /// <summary>With an open middle: how far the furthest HQ is from it, as the share of all sites that are nearer, in thousandths, and by how much another may be nearer than that one.</summary>
    private const int RingAtPerMille = 900;

    /// <summary>See <see cref="RingAtPerMille"/>.</summary>
    private const int RingPerMille = 140;

    public static bool TryPlace(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        MapTerrain terrain = draft.Terrain;
        int insetCost = (int)(draft.Rules.HqEdgeInset / MapTerrain.CellSize * GroundDistanceField.StraightCost);
        int flatCost = (int)(draft.Rules.HqFlatClearance / MapTerrain.CellSize * GroundDistanceField.StraightCost);
        List<int> candidates = new();
        for (int i = 0; i < terrain.CellCount; i++)
        {
            if (terrain.IsWalkable(i) && terrain.EdgeDistanceCost(i) >= insetCost && terrain.FlatDistanceCost(i) >= flatCost)
            {
                candidates.Add(i);
            }
        }

        int count = draft.Rules.HqCount;
        if (candidates.Count < count)
        {
            failure = count == 2 ? "The Map is too small to fit both HQs." : $"The Map is too small to fit {count} HQs.";
            return false;
        }

        bool elevated = terrain.MaxLevel > 0;
        if (elevated)
        {
            // Prefer sites with open level ground all round, so every side has room to build.
            int roomyCost = (int)(draft.Rules.BuildableAreaRadius * draft.Rules.RoomyHqSiteShare / MapTerrain.CellSize * GroundDistanceField.StraightCost);
            List<int> roomy = candidates.FindAll(cell => terrain.FlatDistanceCost(cell) >= roomyCost);
            if (draft.OpenMiddle > 0f && AsFarFromMiddle(terrain, roomy) is var ring && ring.Count >= count && TryPick(draft, ring, elevated, random, out int[] ringSites))
            {
                draft.SetHqs(ringSites);
                failure = MapFailure.None;
                return true;
            }

            if (roomy.Count >= count && TryPick(draft, roomy, elevated, random, out int[] roomySites))
            {
                draft.SetHqs(roomySites);
                failure = MapFailure.None;
                return true;
            }
        }

        if (!TryPick(draft, candidates, elevated, random, out int[] sites))
        {
            failure = $"The HQs can't be at least {draft.Rules.MinHqGroundDistance:0} m apart by ground.";
            return false;
        }

        draft.SetHqs(sites);
        failure = MapFailure.None;
        return true;
    }

    /// <summary>Those of <paramref name="cells"/> from which the middle of the Map is about as far, and as far as it can be for a good many of them.</summary>
    private static List<int> AsFarFromMiddle(MapTerrain terrain, List<int> cells)
    {
        var field = GroundDistanceField.From(terrain, terrain.Index(terrain.CellsX / 2, terrain.CellsZ / 2));
        List<int> ways = [.. cells.Where(field.IsReachable).Select(field.CostAt).Order()];
        if (ways.Count == 0)
        {
            return [];
        }

        int most = ways[(ways.Count - 1) * RingAtPerMille / 1000];
        return cells.FindAll(cell => field.IsReachable(cell) && field.CostAt(cell) <= most && field.CostAt(cell) * 1000L >= most * (1000L - RingPerMille));
    }

    /// <summary>Picks one HQ site per Side, in Seat order.</summary>
    private static bool TryPick(MapDraft draft, List<int> candidates, bool elevated, MapRandom random, out int[] sites)
    {
        if (draft.Rules.HqCount == 2)
        {
            bool picked = TryPickPair(draft, candidates, elevated, random, out int a, out int b);
            sites = [a, b];
            return picked;
        }

        return MultiHqPlacement.TryPick(draft, candidates, random, cell => Separation(draft.Terrain, cell, elevated, draft.Rules.ElevatedHqDetourCapPercent), out sites);
    }

    /// <summary>Picks the HQ pair; <paramref name="a"/>, picked last, goes to the first player.</summary>
    private static bool TryPickPair(MapDraft draft, List<int> candidates, bool elevated, MapRandom random, out int a, out int b)
    {
        MapTerrain terrain = draft.Terrain;
        int start = random.Pick(candidates);
        int cap = draft.Rules.ElevatedHqDetourCapPercent;
        float share = draft.Rules.HqNearlyFarthestShare;
        a = Farthest(Separation(terrain, start, elevated, cap), candidates);
        b = PickNearlyFarthest(Separation(terrain, a, elevated, cap), candidates, share, random);
        a = PickNearlyFarthest(Separation(terrain, b, elevated, cap), candidates, share, random);
        float meters = GroundDistanceField.From(terrain, b).MetersAt(a);
        return !float.IsInfinity(meters) && meters >= draft.Rules.MinHqGroundDistance;
    }

    /// <summary>
    /// How far each cell is from <paramref name="from"/> for choosing HQs: the ground-path cost,
    /// capped on elevated Maps by <see cref="MapGenerationRules.ElevatedHqDetourCapPercent"/> of the straight line.
    /// </summary>
    internal static Func<int, int> Separation(MapTerrain terrain, int from, bool elevated, int detourCapPercent)
    {
        var field = GroundDistanceField.From(terrain, from);
        if (!elevated)
        {
            return field.CostAt;
        }

        int fx = terrain.XOf(from);
        int fz = terrain.ZOf(from);
        int[] known = new int[terrain.CellCount];
        return cell => known[cell] > 0 ? known[cell] : known[cell] = Capped(cell);

        int Capped(int cell)
        {
            int cost = field.CostAt(cell);
            if (cost == GroundDistanceField.Unreachable)
            {
                return cost;
            }

            long dx = terrain.XOf(cell) - fx;
            long dz = terrain.ZOf(cell) - fz;
            int straight = (int)SimMath.Sqrt((dx * dx + dz * dz) * (long)GroundDistanceField.StraightCost * GroundDistanceField.StraightCost);
            return SimMath.Min(cost, straight * detourCapPercent / 100);
        }
    }

    internal static int Farthest(Func<int, int> separation, List<int> candidates)
    {
        int best = candidates[0];
        int bestCost = -1;
        foreach (int cell in candidates)
        {
            int cost = separation(cell);
            if (cost != GroundDistanceField.Unreachable && cost > bestCost)
            {
                best = cell;
                bestCost = cost;
            }
        }

        return best;
    }

    internal static int PickNearlyFarthest(Func<int, int> separation, List<int> candidates, float nearlyFarthestShare, MapRandom random)
    {
        int[] costs = [.. candidates.Select(separation)];
        int farthest = -1;
        foreach (int cost in costs)
        {
            farthest = cost == GroundDistanceField.Unreachable ? farthest : SimMath.Max(farthest, cost);
        }

        // Where none can be reached, the first counts as the farthest.
        int threshold = (int)((farthest < 0 ? costs[0] : farthest) * nearlyFarthestShare);
        List<int> nearlyFarthest = new();
        for (int i = 0; i < costs.Length; i++)
        {
            if (costs[i] != GroundDistanceField.Unreachable && costs[i] >= threshold)
            {
                nearlyFarthest.Add(candidates[i]);
            }
        }

        return random.Pick(nearlyFarthest);
    }
}
