using System;
using System.Collections.Generic;
using NexusClash.Match;

namespace NexusClash.World.MapGeneration;

/// <summary>
/// Picks the HQ sites of a Map for three or four Sides (FFA and 2v2) for <see cref="HqPlacement"/>:
/// the sites spread out so the closest two stand as far apart by ground as possible. A farthest-point
/// sweep from a candidate drawn from the seed finds a spread, then each site is re-picked at random
/// among the cells nearly as far from the others, so HQs don't always sit in the same spots. In 2v2
/// allies start next to each other and each Team holds one half of the Map (<see cref="TryPickTeams"/>).
/// </summary>
internal static class MultiHqPlacement
{
    /// <summary>How many times every site is re-picked among the nearly farthest cells.</summary>
    private const int RefineRounds = 2;

    public static bool TryPick(MapDraft draft, List<int> candidates, MapRandom random, Func<int, Func<int, int>> separationFrom, out int[] sites)
    {
        Dictionary<int, Func<int, int>> separations = new();
        Func<int, int> SeparationFrom(int cell)
        {
            if (!separations.TryGetValue(cell, out Func<int, int>? separation))
            {
                separation = separationFrom(cell);
                separations[cell] = separation;
            }

            return separation;
        }

        if (draft.Rules.Format == MatchFormat.TwoVsTwo)
        {
            return TryPickTeams(draft, candidates, random, SeparationFrom, out sites) && AreFarEnoughApart(draft, sites);
        }

        int count = draft.Rules.HqCount;
        List<int> picked = new() { HqPlacement.Farthest(SeparationFrom(random.Pick(candidates)), candidates) };
        while (picked.Count < count)
        {
            picked.Add(HqPlacement.Farthest(NearestOf(picked, SeparationFrom), candidates));
        }

        for (int round = 0; round < RefineRounds; round++)
        {
            for (int i = 0; i < count; i++)
            {
                List<int> others = new(picked);
                others.RemoveAt(i);
                picked[i] = HqPlacement.PickNearlyFarthest(NearestOf(others, SeparationFrom), candidates, draft.Rules.HqNearlyFarthestShare, random);
            }
        }

        sites = picked.ToArray();
        return AreFarEnoughApart(draft, sites);
    }

    /// <summary>
    /// The 2v2 sites in Seat order: the Teams' first HQs at the two ends furthest apart, as in 1v1,
    /// then each ally on its Team's half, at least <see cref="MapGenerationRules.MinAllyHqGroundDistance"/>
    /// from its partner and as far from the enemy HQs as that allows. Each site is then re-picked
    /// among the cells nearly as far from the enemy HQs.
    /// </summary>
    private static bool TryPickTeams(MapDraft draft, List<int> candidates, MapRandom random, Func<int, Func<int, int>> separationFrom, out int[] sites)
    {
        float share = draft.Rules.HqNearlyFarthestShare;
        int allyCost = (int)(draft.Rules.MinAllyHqGroundDistance / MapTerrain.CellSize * GroundDistanceField.StraightCost);
        int first = HqPlacement.Farthest(separationFrom(random.Pick(candidates)), candidates);
        int third = HqPlacement.PickNearlyFarthest(separationFrom(first), candidates, share, random);
        first = HqPlacement.PickNearlyFarthest(separationFrom(third), candidates, share, random);
        Func<int, int> fromFirst = separationFrom(first);
        Func<int, int> fromThird = separationFrom(third);
        List<int>[] halves = [new(), new()];
        foreach (int cell in candidates)
        {
            halves[fromFirst(cell) <= fromThird(cell) ? 0 : 1].Add(cell);
        }

        sites = [first, -1, third, -1];
        for (int round = 0; round <= RefineRounds; round++)
        {
            for (int i = 0; i < sites.Length; i++)
            {
                if (round == 0 && sites[i] >= 0)
                {
                    continue;
                }

                int partner = sites[i ^ 1];
                List<int> enemies = new();
                int enemyTeam = i < 2 ? 2 : 0;
                foreach (int site in new[] { sites[enemyTeam], sites[enemyTeam + 1] })
                {
                    if (site >= 0)
                    {
                        enemies.Add(site);
                    }
                }

                Func<int, int> fromPartner = separationFrom(partner);
                List<int> spots = halves[i / 2].FindAll(cell => fromPartner(cell) >= allyCost);
                if (spots.Count == 0)
                {
                    return false;
                }

                Func<int, int> fromEnemies = NearestOf(enemies, separationFrom);
                sites[i] = round == 0
                    ? HqPlacement.Farthest(fromEnemies, spots)
                    : HqPlacement.PickNearlyFarthest(fromEnemies, spots, share, random);
            }
        }

        return true;
    }

    /// <summary>How far each cell is from the nearest of <paramref name="sites"/>.</summary>
    private static Func<int, int> NearestOf(List<int> sites, Func<int, Func<int, int>> separationFrom)
    {
        List<Func<int, int>> fields = sites.ConvertAll(site => separationFrom(site));
        return cell =>
        {
            int nearest = int.MaxValue;
            foreach (Func<int, int> field in fields)
            {
                int cost = field(cell);
                if (cost == GroundDistanceField.Unreachable)
                {
                    return cost;
                }

                nearest = Math.Min(nearest, cost);
            }

            return nearest;
        };
    }

    /// <summary>
    /// Enemy HQs stand at least <see cref="MapGenerationRules.MinHqGroundDistance"/> apart by ground,
    /// and allied HQs at least <see cref="MapGenerationRules.MinAllyHqGroundDistance"/>.
    /// </summary>
    private static bool AreFarEnoughApart(MapDraft draft, int[] sites)
    {
        IReadOnlyList<SideId> sides = MatchFormats.Sides(draft.Rules.Format);
        for (int a = 0; a < sites.Length; a++)
        {
            var field = GroundDistanceField.From(draft.Terrain, sites[a]);
            for (int b = a + 1; b < sites.Length; b++)
            {
                float least = MatchFormats.AreAllies(draft.Rules.Format, sides[a], sides[b])
                    ? draft.Rules.MinAllyHqGroundDistance
                    : draft.Rules.MinHqGroundDistance;
                float meters = field.MetersAt(sites[b]);
                if (float.IsInfinity(meters) || meters < least)
                {
                    return false;
                }
            }
        }

        return true;
    }
}
