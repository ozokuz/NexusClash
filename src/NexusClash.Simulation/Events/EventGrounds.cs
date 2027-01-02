using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Events;

/// <summary>
/// Finds places on a finished Map that every Team can race to on equal terms. It works with what the Map generator made and changes nothing
/// in it. Ways are walked as Freight measures them, in whole numbers, so every machine finds the same places.
/// </summary>
internal static class EventGrounds
{
    private const int PerMille = 1000;

    /// <summary>By how much the most unfairness allowed rises at a time while there are too few places. How fine the search is, and no tuning.</summary>
    private const int UnfairStep = 50;

    /// <summary>
    /// The places <paramref name="rules"/> asks for, as far apart as they can be, or fewer when the Map has no more that are fair. Only when those
    /// are too few for a race at all do less fair ones count too, no less fair than needed. The first is the fairest of all. In each, the nearest HQ of every Team has about as long a way, and so has the next one: of partners, one
    /// may be nearer than the other.
    /// </summary>
    /// <param name="ground">Where a Unit can walk, with everything in the way that stands on the Map.</param>
    /// <param name="grid">The Build grid, whose cells each place covers.</param>
    /// <param name="terrain">The Map's ground; null when it is flat.</param>
    /// <param name="homes">The HQs of each Team.</param>
    /// <param name="blocked">What stands on the Map, which the places keep clear of.</param>
    /// <param name="kept">A place the Map kept free for the first of them; null when it kept none. With it there are enough, so none less fair than usual is added.</param>
    /// <param name="alsoOn">The ground as it is at another time, such as before anything stands on the places kept free: a place is then never less fair than <see cref="EventGroundsRecord.MostUnfairPerMille"/>. Null when <paramref name="ground"/> is all that counts.</param>
    public static List<Vector3> Choose(
        EventGroundsRecord rules, WalkingGround ground, BuildGrid grid, MapTerrain? terrain, float rampClearance, IReadOnlyList<NavFootprint[]> homes, NavFootprint[] blocked, Vector3? kept = null, WalkingGround? alsoOn = null)
    {
        int[][][] ways = WaysFrom(homes, ground);
        int[][][]? alsoWays = alsoOn == null ? null : WaysFrom(homes, alsoOn);
        Vector2 footprint = new(rules.Cells * BuildGrid.CellSize);
        float reach = (footprint.X * 0.5f) + (rules.ClearCells * BuildGrid.CellSize);
        List<(Vector3 Spot, int Unfair)> open = [];
        int mostEver = SimMath.Max(rules.UnfairPerMille, rules.MostUnfairPerMille);
        int most = kept != null ? rules.UnfairPerMille : mostEver;

        // Every other cell is near enough, and a quarter of the work.
        for (int z = 0; z < grid.CellsZ; z += 2)
        {
            for (int x = 0; x < grid.CellsX; x += 2)
            {
                Vector3 spot = grid.SnapFootprint(new Vector3(grid.Origin.X + (x * BuildGrid.CellSize), 0f, grid.Origin.Y + (z * BuildGrid.CellSize)), footprint);
                if (IsInside(grid, spot, reach) && OpenGround.IsOpen(terrain, spot, reach, rampClearance, blocked)
                    && Unfairness(ground, ways, new NavFootprint(spot, footprint)) is int unfair && unfair <= most
                    && (alsoWays == null || Unfairness(alsoOn!, alsoWays, new NavFootprint(spot, footprint)) <= mostEver))
                {
                    open.Add((terrain?.OnGround(spot) ?? spot, unfair));
                }
            }
        }

        int limit = rules.UnfairPerMille;
        List<Vector3> chosen = Spread(rules, [.. open.Where(each => each.Unfair <= limit)], kept);
        while (chosen.Count < rules.LeastCount && limit < most)
        {
            limit = SimMath.Min(limit + UnfairStep, most);
            chosen = Spread(rules, [.. open.Where(each => each.Unfair <= limit)], kept);
        }

        return chosen;
    }

    private static int[][][] WaysFrom(IReadOnlyList<NavFootprint[]> homes, WalkingGround ground) => [.. homes.Select(team => team.Select(home => ground.DistancesFrom([home])).ToArray())];

    /// <summary>Up to as many of the <paramref name="fair"/> places as <paramref name="rules"/> asks for, as far apart as they can be.</summary>
    private static List<Vector3> Spread(EventGroundsRecord rules, List<(Vector3 Spot, int Unfair)> fair, Vector3? kept)
    {
        List<Vector3> chosen = kept is Vector3 first ? [first] : [];
        while (chosen.Count < rules.Count && fair.Count > 0)
        {
            // The fairest first; then always the one furthest from those there are, the fairer of two alike, the first found of two still alike.
            (Vector3 Spot, int Unfair) best = fair[0];
            float furthest = chosen.Count == 0 ? 0f : DistanceSquared(chosen, best.Spot);
            foreach ((Vector3 Spot, int Unfair) each in fair)
            {
                float distance = chosen.Count == 0 ? 0f : DistanceSquared(chosen, each.Spot);
                if (distance > furthest || (distance == furthest && each.Unfair < best.Unfair))
                {
                    best = each;
                    furthest = distance;
                }
            }

            if (chosen.Count > 0 && furthest < rules.LeastSpacing * rules.LeastSpacing)
            {
                break;
            }

            chosen.Add(best.Spot);
        }

        return chosen;
    }

    private static bool IsInside(BuildGrid grid, Vector3 spot, float reach) =>
        spot.X - reach >= grid.Origin.X && spot.Z - reach >= grid.Origin.Y
        && spot.X + reach <= grid.Origin.X + (grid.CellsX * BuildGrid.CellSize) && spot.Z + reach <= grid.Origin.Y + (grid.CellsZ * BuildGrid.CellSize);

    /// <summary>
    /// By how much the shortest way of a Team to <paramref name="place"/> falls short of the longest one, in thousandths of that, for the HQs
    /// of equal rank where it is most. Null when an HQ has no way there.
    /// </summary>
    private static int? Unfairness(WalkingGround ground, int[][][] ways, NavFootprint place)
    {
        List<int[]> teams = [];
        foreach (int[][] team in ways)
        {
            int[] lengths = new int[team.Length];
            for (int i = 0; i < team.Length; i++)
            {
                // What covers a Map leaves pockets with room for a place, which nobody gets into without clearing a way.
                if (!ground.IsReached(team[i], place) || ground.WayFrom(team[i], place) is not int way)
                {
                    return null;
                }

                lengths[i] = way;
            }

            System.Array.Sort(lengths);
            teams.Add(lengths);
        }

        int worst = 0;
        for (int rank = 0; rank < teams.Max(team => team.Length); rank++)
        {
            int[] alike = [.. teams.Where(team => team.Length > rank).Select(team => team[rank])];
            worst = SimMath.Max(worst, (alike.Max() - alike.Min()) * PerMille / SimMath.Max(1, alike.Max()));
        }

        return worst;
    }

    private static float DistanceSquared(List<Vector3> chosen, Vector3 spot)
    {
        float nearest = float.MaxValue;
        foreach (Vector3 other in chosen)
        {
            nearest = SimMath.Min(nearest, SimMath.LengthSquared(new Vector2(other.X - spot.X, other.Z - spot.Z)));
        }

        return nearest;
    }
}
