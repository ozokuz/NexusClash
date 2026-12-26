using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// A Ramp that begins the match closed, for something that may open it: a shortcut up to High ground where nobody starts, which can always be reached another way too. A Map without such a Ramp has none closed.
/// Whoever closes it asks the finished Map for the place with this <paramref name="Use"/>, which covers the Ramp.
/// </summary>
/// <param name="UnfairPerMille">By how much one Team's way to the nearer end of it may be shorter than another's, in thousandths of the longer one.</param>
/// <param name="LeastCells">How large the flat ground it leads up to is at least, in cells.</param>
/// <param name="LeastGainPerMille">By how much of the way up there it shortens that for some Team at least, in thousandths.</param>
/// <param name="MostDetourPerMille">How much longer the ways to other HQs, to one's own first Deposits and to the places kept free may be while it is closed, in thousandths.</param>
public sealed record ClosedRampRules(DefinitionId Use, int UnfairPerMille, int LeastCells, int LeastGainPerMille, int MostDetourPerMille)
{
    /// <summary>True when a Map can be made with these numbers.</summary>
    public bool IsSound => UnfairPerMille is >= 0 and < ClosedRamp.PerMille && LeastCells >= 1 && LeastGainPerMille is >= 0 and < ClosedRamp.PerMille && MostDetourPerMille >= 0;
}

/// <summary>Chooses the Ramp of <see cref="ClosedRampRules"/> on a Map where everything else stands. It draws nothing at random and moves nothing, so the Map is as it would be without.</summary>
internal static class ClosedRamp
{
    public const int PerMille = 1000;

    public static bool TryClose(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        failure = MapFailure.None;
        if (draft.Rules.ClosedRamp is not ClosedRampRules rules || draft.Terrain.Ramps.Count == 0)
        {
            return true;
        }

        MapTerrain terrain = draft.Terrain;
        var areas = LevelAreas.Compute(terrain);
        HashSet<int> homes = [.. draft.HqCells.Select(areas.AreaOf)];
        List<GroundRect>[] solids = [.. draft.Sides.Select(side => MapFairness.SolidFootprints(draft, side))];
        GroundDistanceField[] open = [.. draft.Sides.Select((side, i) => GroundDistanceField.From(terrain, draft.HqCell(side), solids[i]))];
        int[][] errands = [.. draft.Sides.Select(side => ErrandsOf(draft, side))];
        MapRamp? best = null;
        int bestGain = -1;
        foreach (MapRamp ramp in terrain.Ramps)
        {
            int area = areas.AreaOf(CellOf(terrain, ramp.TopLanding(terrain)));
            if (area < 0 || homes.Contains(area) || areas.Size(area) < rules.LeastCells)
            {
                continue;
            }

            GroundRect closed = Around(terrain, ramp);
            GroundDistanceField[] shut = [.. draft.Sides.Select((side, i) => GroundDistanceField.From(terrain, draft.HqCell(side), [.. solids[i], closed]))];
            if (GainOf(draft, rules, ramp, open, shut, errands) is int gain && gain > bestGain && PlaceReservation.StaysFair(draft, closed))
            {
                best = ramp;
                bestGain = gain;
            }
        }

        if (best != null)
        {
            GroundRect place = Around(terrain, best);
            Vector2 middle = place.Position + (place.Size * 0.5f);
            Vector3 center = new(middle.X, 0f, middle.Y);
            center.Y = best.HeightAt(terrain, center);
            draft.Reserve([new ReservedPlace(rules.Use, draft.NextReservedSet, PlaceSharing.Everyone, [.. draft.Sides], center, place.Size)]);
        }

        return true;
    }

    /// <summary>How much <paramref name="ramp"/> shortens the ways up, over all Teams, in thousandths; null when it can't be the one.</summary>
    private static int? GainOf(MapDraft draft, ClosedRampRules rules, MapRamp ramp, GroundDistanceField[] open, GroundDistanceField[] shut, int[][] errands)
    {
        for (int side = 0; side < shut.Length; side++)
        {
            foreach (int cell in errands[side])
            {
                long before = open[side].CostAt(cell);
                long now = shut[side].CostAt(cell);
                if (now == GroundDistanceField.Unreachable ? before != now : now * PerMille > before * (PerMille + rules.MostDetourPerMille))
                {
                    return null;
                }
            }
        }

        int top = CellOf(draft.Terrain, ramp.TopLanding(draft.Terrain));
        int bottom = CellOf(draft.Terrain, ramp.BottomLanding(draft.Terrain));
        int shortest = int.MaxValue;
        int longest = 0;
        int most = 0;
        int sum = 0;
        foreach (IGrouping<TeamId, SideId> team in draft.Sides.GroupBy(side => MatchFormats.TeamOf(draft.Rules.Format, side)))
        {
            int up = team.Min(side => shut[(int)side].CostAt(top));
            int foot = team.Min(side => shut[(int)side].CostAt(bottom));
            if (up == GroundDistanceField.Unreachable || foot == GroundDistanceField.Unreachable)
            {
                return null;
            }

            shortest = SimMath.Min(shortest, SimMath.Min(up, foot));
            longest = SimMath.Max(longest, SimMath.Min(up, foot));
            int gain = (int)((long)(up - team.Min(side => open[(int)side].CostAt(top))) * PerMille / SimMath.Max(1, up));
            most = SimMath.Max(most, gain);
            sum += gain;
        }

        return most >= rules.LeastGainPerMille && (long)(longest - shortest) * PerMille <= (long)longest * rules.UnfairPerMille ? sum : null;
    }

    /// <summary>Where <paramref name="side"/> goes in any case: the other HQs, its first Deposits and the places kept free.</summary>
    private static int[] ErrandsOf(MapDraft draft, SideId side) =>
    [
        .. draft.HqCells,
        .. draft.Clusters.Where(cluster => cluster.Role == ClusterRole.Starter && cluster.Side == side).SelectMany(cluster => cluster.Deposits).Select(deposit => CellOf(draft.Terrain, deposit)),
        .. draft.Reserved.Select(place => CellOf(draft.Terrain, place.Position)),
    ];

    private static int CellOf(MapTerrain terrain, Vector3 position) => terrain.TryWorldToCell(position, out int x, out int z) ? terrain.Index(x, z) : 0;

    private static GroundRect Around(MapTerrain terrain, MapRamp ramp) =>
        new(terrain.Origin + (new Vector2(ramp.MinX, ramp.MinZ) * MapTerrain.CellSize), new Vector2(ramp.SizeX, ramp.SizeZ) * MapTerrain.CellSize);
}
