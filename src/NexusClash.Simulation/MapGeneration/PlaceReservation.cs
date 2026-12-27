using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Keeps places of a Map free that are fair for whoever they are for (<see cref="PlaceSetRules"/>). It runs twice: <see cref="TryPlace"/> takes the places while there is only the ground and the HQs, so that Obstacles
/// and Clusters go round them, and <see cref="TryKeep"/> measures the ways again once those stand, and drops each set that isn't fair any more. It draws nothing at random, so a Map without any is as it always was.
/// </summary>
internal static partial class PlaceReservation
{
    private const int PerMille = 1000;

    /// <summary>Two Teams are neighbours unless a third is nearer to both than this share of the way between them, in thousandths.</summary>
    private const int BetweenPerMille = 800;

    /// <summary>By how much a place for some has to be further from anyone else, in thousandths of the way it is for them.</summary>
    private const int NearerPerMille = 1200;

    /// <summary>How much of the ground closed places and the ways round them take at most, in thousandths.</summary>
    private const int MostClosedPerMille = 250;

    /// <summary>How often another set is looked for when one would cut off ground.</summary>
    private const int MostCutOff = 6;

    /// <summary>By how much less fair the next try for a place that comes last may be, in thousandths.</summary>
    private const int FairnessStep = 110;

    /// <summary>From one length of the way that is tried for a set to the next, in tenths of a metre.</summary>
    private const int WayStep = 20;

    /// <summary>A place that could be used: how far those it is for have to it, how unlike that is for them, and how far everybody else has.</summary>
    private readonly record struct Candidate(Vector3 Spot, int Way, int Unfair, int Others);

    /// <summary>
    /// Where there are closed places it goes through the rules twice, but for those that come last (<see cref="PlaceLast"/>): at first each gets the fewest sets it needs, and then as many more as there is room for. So the places that events could also have don't
    /// take the ground of the closed ones that matter most, and those don't take the one ground that events need.
    /// </summary>
    public static bool TryPlace(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        failure = MapFailure.None;
        PlaceSetRules? firstClosed = FirstClosed(draft);
        IReadOnlyList<PlaceSetRules> all = draft.Rules.Reserved;
        int[] placed = new int[all.Count];

        // At first what everybody shares, the strictest of them first: only the middle is about as far from all, and the others have far more ground to choose from.
        int[] inTurn = [.. Enumerable.Range(0, all.Count).Where(i => !all[i].IsLast)];
        int[] firstInTurn = firstClosed == null ? [] : [.. inTurn.OrderBy(i => all[i].Sharing == PlaceSharing.Everyone ? all[i].UnfairPerMille : PerMille)];
        for (int pass = firstClosed == null ? 1 : 0; pass < 2; pass++)
        {
            foreach (int i in pass == 0 ? firstInTurn : inTurn)
            {
                PlaceSetRules rules = all[i];
                int sets = SetsFor(draft, rules);
                int wanted = pass == 1 ? sets : SimMath.Min(sets, rules == firstClosed ? SimMath.Max(1, rules.LeastSets) : rules.LeastSets);
                if (wanted > placed[i])
                {
                    placed[i] = Place(draft, rules, placed[i], wanted, rules == firstClosed);
                }

                if (rules == firstClosed && placed[i] == 0 && wanted > 0 && draft.NeedsClosed)
                {
                    failure = "There is no fair room for closed places.";
                    return false;
                }
            }
        }

        draft.MissingPlaces = inTurn.Count(i => placed[i] < SimMath.Min(all[i].LeastSets, SetsFor(draft, all[i])));
        if (draft.NeedsClosed && LacksGround(draft))
        {
            failure = "There is no fair ground of a kind that has to be free.";
            return false;
        }

        return true;
    }

    /// <summary>True when there should be some open ground for a use and there is none.</summary>
    private static bool LacksGround(MapDraft draft) =>
        draft.Rules.Reserved.Any(rules => !rules.IsClosed && !rules.IsLast && rules.LeastSets > 0 && !draft.Reserved.Any(place => place.Use == rules.Use));

    /// <summary>Takes sets of <paramref name="rules"/> until there are <paramref name="wanted"/> or no more fit, and says how many there are then.</summary>
    private static int Place(MapDraft draft, PlaceSetRules rules, int placed, int wanted, bool isFirstClosed)
    {
        Ways ways = new(draft, draft.HqFields);
        List<Vector3> open = OpenSpots(draft, rules);
        int cut = 0;
        while (placed < wanted)
        {
            List<ReservedPlace>? set = FindSet(draft, ways, rules, open, placed == 0);
            if (set == null || (rules.IsClosed && CoversTooMuch(draft, set, isFirstClosed && placed == 0 ? PerMille : draft.ClosedPerMille)))
            {
                break;
            }

            if (rules.IsClosed && CutsOff(draft, set))
            {
                // On a slope: the way round it is a dead end. Another place may do.
                open.RemoveAll(spot => set.Exists(place => FlatDistanceSquared(place.Position, spot) < 1f));
                if (++cut > MostCutOff)
                {
                    break;
                }

                continue;
            }

            draft.Reserve(set);
            placed++;
            float reach = (rules.Cells * MapTerrain.CellSize * 0.5f) + (rules.ClearCells * MapTerrain.CellSize);
            open.RemoveAll(spot => set.Exists(place => place.Overlaps(spot, reach, reach) || IsNear(place, spot, rules)));
        }

        return placed;
    }

    public static bool TryKeep(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        failure = MapFailure.None;
        if (draft.Rules.Reserved.Count == 0)
        {
            return true;
        }

        PlaceSetRules? firstClosed = FirstClosed(draft);
        Ways ways = Measured(draft, withClosed: true);

        // What stands there is chosen with the match, and people walk over some of it: a set has to be fair either way.
        Ways? across = firstClosed == null ? null : Measured(draft, withClosed: false);
        foreach (PlaceSetRules rules in draft.Rules.Reserved.Where(rules => !rules.IsLast))
        {
            IGrouping<int, ReservedPlace>[] sets = [.. draft.Reserved.Where(place => place.Use == rules.Use && place.Sharing == rules.Sharing).GroupBy(place => place.Set)];
            int kept = 0;
            foreach (IGrouping<int, ReservedPlace> set in sets)
            {
                if (ways.UnfairnessOf(set) <= rules.UnfairPerMille && (across == null || across.UnfairnessOf(set) <= rules.UnfairPerMille))
                {
                    kept++;
                }
                else
                {
                    draft.Release(set.Key);
                }
            }

            if (kept < SimMath.Min(rules.LeastSets, SetsFor(draft, rules)) && SlotsFor(draft, ways, rules.Sharing).Count > 0)
            {
                draft.Shortage = (PlaceShortage)SimMath.Max((int)draft.Shortage, (int)(!rules.IsClosed ? PlaceShortage.Some : rules == firstClosed ? PlaceShortage.FirstClosed : PlaceShortage.Closed));
            }
        }

        if (LacksGround(draft))
        {
            draft.Shortage = PlaceShortage.All;
        }

        return true;
    }

    /// <summary>False when the ways to some closed places would be unfair once nobody gets through <paramref name="shut"/> either.</summary>
    public static bool StaysFair(MapDraft draft, GroundRect shut)
    {
        (PlaceSetRules Rules, IGrouping<int, ReservedPlace> Places)[] sets = [.. draft.Rules.Reserved.Where(rules => rules.IsClosed)
            .SelectMany(rules => draft.Reserved.Where(place => place.Use == rules.Use && place.Sharing == rules.Sharing).GroupBy(place => place.Set).Select(set => (rules, set)))];
        return sets.Length == 0 || new[] { true, false }.All(withClosed => Measured(draft, withClosed, shut) is var ways && sets.All(set => ways.UnfairnessOf(set.Places) <= set.Rules.UnfairPerMille));
    }

    /// <summary>The ways from every HQ round all that stands on the Map, with the closed places or as if people walked over them, and round <paramref name="shut"/>.</summary>
    private static Ways Measured(MapDraft draft, bool withClosed, GroundRect? shut = null) => new(draft, [.. draft.Sides.Select(side =>
    {
        List<GroundRect> solids = MapFairness.SolidFootprints(draft, side, withClosed);
        if (shut is GroundRect more)
        {
            solids.Add(more);
        }

        return GroundDistanceField.From(draft.Terrain, draft.HqCell(side), solids, cutsCorners: FirstClosed(draft) != null);
    })]);

    /// <summary>The closed places that matter most: those of the first set the rules ask for. A crowded Map gives up all others first.</summary>
    private static PlaceSetRules? FirstClosed(MapDraft draft) => draft.Rules.Reserved.FirstOrDefault(rules => rules.IsClosed);

    /// <summary>Takes the places that come last (<see cref="PlaceSetRules.IsLast"/>), on what ground is still free on a Map that is good without them.</summary>
    public static void PlaceLast(MapDraft draft)
    {
        Ways? ways = null;
        NavFootprint[] deposits = [];
        foreach (PlaceSetRules rules in draft.Rules.Reserved.Where(rules => rules.IsLast))
        {
            if (ways == null)
            {
                ways = Measured(draft, withClosed: true);
                deposits = [.. draft.Clusters.SelectMany(cluster => cluster.Deposits).Select(deposit => new NavFootprint(deposit, draft.Rules.DepositFootprint))];
            }

            float reach = (rules.Cells * MapTerrain.CellSize * 0.5f) + (rules.ClearCells * MapTerrain.CellSize);
            List<Vector3> open = OpenSpots(draft, rules);
            float half = rules.Cells * MapTerrain.CellSize * 0.5f;
            open.RemoveAll(spot => Array.Exists(deposits, deposit => PlacementPreview.Overlaps(deposit, spot, reach, reach))
                || draft.Reserved.Any(place => place.WayRound > 0f && place.Overlaps(spot, half + place.WayRound, half + place.WayRound)));
            for (int found = 0; found < rules.Sets && FindFairSet(draft, ways, rules, open, found == 0) is List<ReservedPlace> set; found++)
            {
                draft.Reserve(set);
                open.RemoveAll(spot => set.Exists(place => place.Overlaps(spot, reach, reach) || IsNear(place, spot, rules)));
            }
        }
    }

    /// <summary>The next set of <paramref name="rules"/>, as fair as the ground that is left lets it be.</summary>
    private static List<ReservedPlace>? FindFairSet(MapDraft draft, Ways ways, PlaceSetRules rules, List<Vector3> open, bool isFirst)
    {
        for (int unfair = SimMath.Min(FairnessStep, rules.UnfairPerMille); ; unfair = SimMath.Min(unfair + FairnessStep, rules.UnfairPerMille))
        {
            if (FindSet(draft, ways, rules with { UnfairPerMille = unfair }, open, isFirst) is List<ReservedPlace> set)
            {
                return set;
            }

            if (unfair == rules.UnfairPerMille)
            {
                return null;
            }
        }
    }

    /// <summary>True when the closed places with <paramref name="set"/> and the ways round them would leave too little for all the rest.</summary>
    private static bool CoversTooMuch(MapDraft draft, List<ReservedPlace> set, int share)
    {
        int ground = 0;
        for (int i = 0; i < draft.Terrain.CellCount; i++)
        {
            ground += draft.Terrain.IsWalkable(i) ? 1 : 0;
        }

        float covered = draft.Reserved.Concat(set).Where(place => place.WayRound > 0f).Sum(place => (place.Size.X + (2f * place.WayRound)) * (place.Size.Y + (2f * place.WayRound)));
        return covered * PerMille > (float)ground * MostClosedPerMille * share / PerMille;
    }

    /// <summary>True when somebody could stand somewhere without a way to it once the closed places of <paramref name="set"/> stand.</summary>
    private static bool CutsOff(MapDraft draft, List<ReservedPlace> set)
    {
        ReservedPlace[] closed = [.. draft.Reserved.Concat(set).Where(place => place.WayRound > 0f)];
        if (Array.TrueForAll(closed, place => draft.Terrain.IsLevelArea(place.Position, (place.Size.X * 0.5f) + place.WayRound, (place.Size.Y * 0.5f) + place.WayRound)))
        {
            return false;
        }

        GroundDistanceField before = draft.FieldFor(SideId.Cyan);
        var after = GroundDistanceField.From(draft.Terrain, draft.HqCell(SideId.Cyan), [.. closed.Select(place => GroundRect.Around(place.Position, place.Size))]);
        for (int cell = 0; cell < draft.Terrain.CellCount; cell++)
        {
            if (before.IsReachable(cell) && !after.IsReachable(cell) && !Array.Exists(closed, place => place.Overlaps(draft.Terrain.CellCenter(cell), MapTerrain.CellSize, MapTerrain.CellSize)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>How many sets of <paramref name="rules"/> this try looks for.</summary>
    private static int SetsFor(MapDraft draft, PlaceSetRules rules) => rules.IsClosed ? ((rules.Sets * draft.ClosedPerMille) + 999) / 1000 : rules.Sets;

    /// <summary>The next set of <paramref name="rules"/>; null when no more fits. The first is the fairest there is, each later one of those shared by everyone is as far from the others as it can be.</summary>
    private static List<ReservedPlace>? FindSet(MapDraft draft, Ways ways, PlaceSetRules rules, List<Vector3> open, bool isFirst)
    {
        List<SideId[]> slots = SlotsFor(draft, ways, rules.Sharing);
        if (slots.Count == 0)
        {
            return null;
        }

        int least = ways.BetweenRivals * rules.LeastWayPerMille / PerMille;
        int most = ways.BetweenRivals * rules.MostWayPerMille / PerMille;
        List<Candidate>[] candidates = [.. slots.Select(slot => ways.Judge(open, slot, rules, least, most))];
        if (candidates.Any(list => list.Count == 0))
        {
            return null;
        }

        Vector3[]? best = null;
        if (rules.Sharing == PlaceSharing.Everyone)
        {
            Candidate chosen = candidates[0][0];
            float furthest = -1f;
            if (isFirst && !rules.IsClosed && LeavingRoom(draft, ways, rules, slots[0], candidates[0]) is Candidate leaving)
            {
                candidates[0] = [leaving];
            }

            foreach (Candidate each in candidates[0])
            {
                float away = isFirst ? 0f : draft.Reserved.Where(place => place.Use == rules.Use).Min(place => FlatDistanceSquared(place.Position, each.Spot));
                if (away > furthest || (away == furthest && each.Unfair < chosen.Unfair))
                {
                    chosen = each;
                    furthest = away;
                }
            }

            best = [chosen.Spot];
        }
        else
        {
            int fairest = rules.UnfairPerMille + 1;
            for (int way = least; way <= most; way += WayStep)
            {
                if (PickMatching(candidates, way, rules.LeastSpacing) is Candidate[] set && Unlike(set, rules.IsClosed) is int unfair && unfair < fairest)
                {
                    best = [.. set.Select(each => each.Spot)];
                    fairest = unfair;
                }
            }
        }

        int number = draft.NextReservedSet;
        return best == null ? null
            : [.. best.Select((spot, i) => new ReservedPlace(rules.Use, number, rules.Sharing, [.. slots[i]], draft.Terrain.OnGround(spot), new Vector2(rules.Cells * MapTerrain.CellSize), rules.IsClosed ? rules.ClearCells * MapTerrain.CellSize : 0f))];
    }

    /// <summary>
    /// The one of <paramref name="open"/> that leaves the fairest room for the closed place everybody shares: both want the middle, and the second to come would find it taken. The two are as fair together
    /// as each one's rules let them be. Null when the Map needs no such closed place, or has it, or has no room for both.
    /// </summary>
    private static Candidate? LeavingRoom(MapDraft draft, Ways ways, PlaceSetRules rules, SideId[] everybody, List<Candidate> open)
    {
        PlaceSetRules? closed = draft.Rules.Reserved.FirstOrDefault(other => other.IsClosed && other.Sharing == PlaceSharing.Everyone && other.LeastSets > 0);
        if (closed == null || draft.Reserved.Any(place => place.Use == closed.Use))
        {
            return null;
        }

        Candidate[] others = [.. ways.Judge(OpenSpots(draft, closed), everybody, closed, ways.BetweenRivals * closed.LeastWayPerMille / PerMille, ways.BetweenRivals * closed.MostWayPerMille / PerMille).OrderBy(each => each.Unfair)];
        float apart = SimMath.Max(closed.LeastSpacing, rules.LeastSpacing);
        float half = rules.Cells * MapTerrain.CellSize * 0.5f;
        float reach = ((closed.Cells * 0.5f) + closed.ClearCells) * MapTerrain.CellSize;
        Candidate? best = null;
        int bestShare = int.MaxValue;
        foreach (Candidate each in open)
        {
            foreach (Candidate other in others)
            {
                int share = SimMath.Max(each.Unfair * PerMille / SimMath.Max(1, rules.UnfairPerMille), other.Unfair * PerMille / SimMath.Max(1, closed.UnfairPerMille));
                if (share >= bestShare)
                {
                    break;
                }

                if (FlatDistanceSquared(each.Spot, other.Spot) >= apart * apart && !PlacementPreview.FootprintsOverlap(each.Spot, half, half, other.Spot, new Vector2(reach * 2f)))
                {
                    best = each;
                    bestShare = share;
                    break;
                }
            }
        }

        return best;
    }

    /// <summary>One candidate of each list whose way is about <paramref name="way"/> and which everybody else is about as far from, in the lists' order; null when two would be too near each other.</summary>
    private static Candidate[]? PickMatching(List<Candidate>[] candidates, int way, int spacing)
    {
        // As far from everybody else as the worst placed of them can have it.
        int others = int.MaxValue;
        foreach (List<Candidate> list in candidates)
        {
            int furthest = 0;
            foreach (Candidate each in list)
            {
                furthest = SimMath.Abs(each.Way - way) <= WayStep ? SimMath.Max(furthest, each.Others) : furthest;
            }

            others = SimMath.Min(others, furthest);
        }

        var set = new Candidate[candidates.Length];
        for (int i = 0; i < candidates.Length; i++)
        {
            int nearest = int.MaxValue;
            foreach (Candidate each in candidates[i])
            {
                int off = (2 * SimMath.Abs(each.Way - way)) + SimMath.Abs(each.Others - others);
                if (off < nearest && !IsNearAny(set.AsSpan(0, i), each.Spot, spacing))
                {
                    set[i] = each;
                    nearest = off;
                }
            }

            if (nearest == int.MaxValue)
            {
                return null;
            }
        }

        return set;
    }

    private static bool IsNearAny(ReadOnlySpan<Candidate> taken, Vector3 spot, int spacing)
    {
        foreach (Candidate each in taken)
        {
            if (FlatDistanceSquared(each.Spot, spot) < spacing * spacing)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>How unlike the places of a set are to those they are for, in thousandths: by the ways to them, by how far everybody else has, and by how unlike each is in itself. How far others have counts half for what is closed, as nobody just walks in.</summary>
    private static int Unlike(IReadOnlyCollection<Candidate> set, bool isClosed) => SimMath.Max(
        set.Max(each => each.Unfair),
        SimMath.Max(Unlike(set.Min(each => each.Way), set.Max(each => each.Way)), Unlike(set.Min(each => each.Others), set.Max(each => each.Others)) / (isClosed ? 2 : 1)));

    private static int Unlike(int shortest, int longest) => (int)((long)(longest - shortest) * PerMille / SimMath.Max(1, longest));

    /// <summary>The Sides each place of a set is for; none when the match has no such sets.</summary>
    private static List<SideId[]> SlotsFor(MapDraft draft, Ways ways, PlaceSharing sharing) => sharing switch
    {
        PlaceSharing.OnePerSide => [.. draft.Sides.Select(side => new[] { side })],
        PlaceSharing.OnePerPair => ways.Neighbours(),
        _ => [[.. draft.Sides]],
    };

    /// <summary>Where a place of <paramref name="rules"/> could stand now: on good ground, and clear of the HQs and of all places that are taken.</summary>
    private static List<Vector3> OpenSpots(MapDraft draft, PlaceSetRules rules)
    {
        float half = rules.Cells * MapTerrain.CellSize * 0.5f;
        float reach = half + (rules.ClearCells * MapTerrain.CellSize);
        NavFootprint[] blocked = [.. draft.Sides.Select(side => new NavFootprint(draft.HqPosition(side), draft.Rules.HqFootprint)), .. draft.Reserved.Select(place => place.Footprint)];
        Vector3[] hqs = [.. draft.Sides.Select(draft.HqPosition)];
        Vector3[] taken = [.. draft.Reserved.Select(place => place.Position)];
        float fromHq = rules.IsClosed ? draft.Rules.BuildableAreaRadius + half : 0f;
        List<Vector3> spots = [];
        foreach (Vector3 spot in draft.GroundFor(rules, () => GoodGround(draft, rules)))
        {
            if (IsFree(spot))
            {
                spots.Add(spot);
            }
        }

        return spots;

        // Plain loops: this is asked for every spot of the Map, for every kind of place and every choice of HQs.
        bool IsFree(Vector3 spot)
        {
            foreach (Vector3 hq in hqs)
            {
                if (FlatDistanceSquared(hq, spot) < fromHq * fromHq)
                {
                    return false;
                }
            }

            foreach (Vector3 other in taken)
            {
                if (FlatDistanceSquared(other, spot) < rules.LeastSpacing * rules.LeastSpacing)
                {
                    return false;
                }
            }

            foreach (NavFootprint other in blocked)
            {
                if (PlacementPreview.Overlaps(other, spot, reach, reach))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Every spot whose ground could hold a place of <paramref name="rules"/> on the bare Map. All round what will be closed people walk, so there it may climb but for the cells from which they get in.</summary>
    private static List<Vector3> GoodGround(MapDraft draft, PlaceSetRules rules)
    {
        MapTerrain terrain = draft.Terrain;
        BuildGrid grid = new(terrain.CellsX, terrain.CellsZ, terrain.Origin);
        Vector2 size = new(rules.Cells * MapTerrain.CellSize);
        float half = size.X * 0.5f;
        float reach = half + (rules.ClearCells * MapTerrain.CellSize);
        float level = rules.IsClosed ? half + MapTerrain.CellSize : reach;
        CellCounts walkable = new(terrain, terrain.IsWalkable);
        CellCounts[] levels = [.. Enumerable.Range(0, terrain.MaxLevel + 1).Select(each => new CellCounts(terrain, cell => terrain.IsWalkable(cell) && !terrain.IsRamp(cell) && terrain.LevelAt(cell) == each))];
        List<Vector3> spots = [];

        // Every other cell is near enough, and a quarter of the work.
        for (int z = 0; z < terrain.CellsZ; z += 2)
        {
            for (int x = 0; x < terrain.CellsX; x += 2)
            {
                Vector3 spot = grid.SnapFootprint(terrain.CellCenter(x, z), size);
                if (IsAll(walkable, spot, reach) && IsAll(levels[terrain.LevelAt(terrain.Index(x, z))], spot, level) && !terrain.IsNearRamp(spot, rules.IsClosed ? half : reach, rules.IsClosed ? half : reach, draft.Rules.RampBuildClearance))
                {
                    spots.Add(spot);
                }
            }
        }

        return spots;

        bool IsAll(CellCounts counts, Vector3 spot, float reach)
        {
            terrain.CellRange(spot, reach, reach, out int minX, out int maxX, out int minZ, out int maxZ);
            return counts.In(minX, maxX, minZ, maxZ) == (maxX - minX + 1) * (maxZ - minZ + 1);
        }
    }

    private static bool IsNear(ReservedPlace place, Vector3 spot, PlaceSetRules rules) => FlatDistanceSquared(place.Position, spot) < rules.LeastSpacing * rules.LeastSpacing;

    private static float FlatDistanceSquared(Vector3 a, Vector3 b) => SimMath.LengthSquared(new Vector2(a.X - b.X, a.Z - b.Z));
}
