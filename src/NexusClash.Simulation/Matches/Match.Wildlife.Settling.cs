using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Wildlife;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Where animals live when a match begins. Those that defend their food are shared out: every Side has as many groups near it as any other, and the
/// food nearest to its HQ is free. The others live where no Side has a much shorter way to them than another. All of it follows from the Map seed.
/// </summary>
public sealed partial class Match
{
    /// <summary>How many places a group is offered that lives where it likes.</summary>
    private const int HomesOffered = 800;

    /// <summary>To how many of them it looks for the ways.</summary>
    private const int HomesWalkedTo = 32;

    /// <summary>The longest of the ways to what is shared out is shorter than so many times the shortest.</summary>
    private const float MostUnevenShares = 1.5f;

    /// <summary>A place for something new has so much free ground to each side, in metres.</summary>
    private const float OpenGroundHalf = 3.5f;

    /// <summary>And so much where no such place is left.</summary>
    private const float TightGroundHalf = 2f;

    /// <summary>Deposits of one Good so near to each other count as one place to eat, in metres.</summary>
    private const float SameFoodWithin = 8f;

    private void SettleWildlife()
    {
        List<Vector3> hqs = Environment.Wildlife.Count > 0 ? HqPlaces() : [];
        for (int kind = 0; kind < Environment.Wildlife.Count; kind++)
        {
            WildlifeRecord animal = Environment.Wildlife[kind];
            List<Vector3> homes = animal.Habit is DefendsFood food ? ShareOutFood(animal, kind, food, hqs) : FindFairHomes(animal.ClearOfHq, kind + 1, hqs, animal.Groups, [], HasRoomForAnimals);
            if (homes.Count == 0 && animal.Habit is not DefendsFood)
            {
                // Rather a little crowded than nowhere.
                homes = FindFairHomes(animal.ClearOfHq, kind + 1, hqs, animal.Groups, [], place => IsOpenGround(place, TightGroundHalf));
            }

            foreach (Vector3 home in homes)
            {
                SettleAnimals(kind, home);
            }
        }
    }

    private List<Vector3> HqPlaces()
    {
        List<Vector3> places = [];
        foreach (SideId side in _sides)
        {
            places.Add(HqPlaceOf(side));
        }

        return places;
    }

    /// <summary>
    /// The places to eat for the groups of <paramref name="animal"/>. Every Side gets as many as any other, of what is nobody's nearest, and about as far from its HQ. Where
    /// the Map has too few for that, the groups are fewer and every Side is as far from the nearest of them: at food that lies so, or else at food that is there
    /// for them alone.
    /// </summary>
    private List<Vector3> ShareOutFood(WildlifeRecord animal, int kind, DefendsFood habit, List<Vector3> hqs)
    {
        List<(Vector3 Place, float[] Ways)> spare = FindSpareFood(animal, habit, hqs);
        List<Vector3> homes = [];
        for (int round = 0; round < animal.Groups; round++)
        {
            int[] best = BestShares(spare, hqs.Count);
            if (best.Length == 0)
            {
                return [.. homes, .. FindSharedFood(animal, kind, habit, hqs, spare, (animal.Groups - round) * SimMath.Max(1, hqs.Count / 2))];
            }

            homes.AddRange(System.Array.ConvertAll(best, index => spare[index].Place));
            System.Array.Sort(best);
            for (int i = best.Length - 1; i >= 0; i--)
            {
                spare.RemoveAt(best[i]);
            }
        }

        return homes;
    }

    /// <summary>Every place to eat but the nearest of each Side, with the way each Side has to it.</summary>
    private List<(Vector3 Place, float[] Ways)> FindSpareFood(WildlifeRecord animal, DefendsFood habit, List<Vector3> hqs)
    {
        List<(Vector3 Place, float[] Ways)> places = [];
        foreach (DepositState deposit in _deposits)
        {
            if (deposit.PlaceGood is DefinitionId good && habit.Foods.Contains(good) && !places.Exists(known => UnitMover.FlatDistance(known.Place, deposit.Position) < SameFoodWithin))
            {
                places.Add((deposit.Position, WaysTo(deposit.Position, hqs)));
            }
        }

        HashSet<int> free = [];
        for (int side = 0; side < hqs.Count; side++)
        {
            int nearest = 0;
            for (int i = 1; i < places.Count; i++)
            {
                nearest = places[i].Ways[side] < places[nearest].Ways[side] ? i : nearest;
            }

            free.Add(nearest);
        }

        List<(Vector3 Place, float[] Ways)> spare = [];
        for (int i = 0; i < places.Count; i++)
        {
            if (!free.Contains(i) && IsClearOfHqs(places[i].Place, animal.ClearOfHq) && !float.IsPositiveInfinity(Most(places[i].Ways)))
            {
                spare.Add(places[i]);
            }
        }

        return spare;
    }

    /// <summary>One of <paramref name="spare"/> for each Side, so that their ways to them differ least; empty when there are too few, or they would differ too much.</summary>
    private static int[] BestShares(List<(Vector3 Place, float[] Ways)> spare, int sides)
    {
        int[] best = [];
        float least = MostUnevenShares;
        int[] tried = new int[sides];
        Try(0, float.MaxValue, 0f);
        return best;

        void Try(int side, float shortest, float longest)
        {
            if (side == sides)
            {
                least = longest / shortest;
                best = [.. tried];
                return;
            }

            for (int i = 0; i < spare.Count; i++)
            {
                float shorter = SimMath.Min(shortest, spare[i].Ways[side]);
                float longer = SimMath.Max(longest, spare[i].Ways[side]);
                if (longer < shorter * least && System.Array.IndexOf(tried, i, 0, side) < 0)
                {
                    tried[side] = i;
                    Try(side + 1, shorter, longer);
                }
            }
        }
    }

    /// <summary><paramref name="count"/> places to eat that are nobody's, from each Side about as far to the nearest of them: what is spare, and new ones.</summary>
    private List<Vector3> FindSharedFood(WildlifeRecord animal, int kind, DefendsFood habit, List<Vector3> hqs, List<(Vector3 Place, float[] Ways)> spare, int count)
    {
        List<Vector3> homes = [];
        foreach (Vector3 place in FindFairHomes(animal.ClearOfHq, kind + 1, hqs, count, spare, HasRoomForAnimals))
        {
            if (spare.Exists(food => food.Place == place))
            {
                homes.Add(place);
                continue;
            }

            homes.Add(CreateDeposit(habit.Foods[0], BuildGrid.SnapFootprint(place, Settings.ClusterDepositFootprint), DepositYieldOf(habit.Foods[0])).Position);
            Pathfinder.ApplyChanges();
        }

        return homes;
    }

    /// <summary>
    /// <paramref name="count"/> of the places chance offers and of <paramref name="known"/>, apart from each other and clear of every HQ, so that the ways of the Sides to the
    /// nearest of them differ least. What chance offers has to have the room asked for. None when the longest of the ways would be more than <paramref name="mostUneven"/> times the shortest.
    /// </summary>
    /// <param name="offers">How many places chance offers. Where few have room it takes more of them to find fair ones.</param>
    /// <param name="ratherFewer">True to take the most that are fair where all asked for would not be, instead of none.</param>
    private List<Vector3> FindFairHomes(float clearOfHq, int stream, List<Vector3> hqs, int count, List<(Vector3 Place, float[] Ways)> known, System.Predicate<Vector3> hasRoom, float mostUneven = float.PositiveInfinity, int offers = HomesOffered, bool ratherFewer = false)
    {
        if (count <= 0)
        {
            return [];
        }

        // One of several homes is shared by so many Sides.
        int sharers = SimMath.Max(2, hqs.Count / count);
        var random = MatchRandom.ForAnimals(Settings.MapSeed, stream);
        Vector2 size = Map!.Size * 0.9f;
        List<(float Gap, Vector3 Place)> offered = [];
        for (int i = 0; i < offers; i++)
        {
            Vector3 spot = new((float)(random.NextDouble() - 0.5) * size.X, 0f, (float)(random.NextDouble() - 0.5) * size.Y);
            if (IsClearOfHqs(spot, clearOfHq))
            {
                List<float> flat = hqs.ConvertAll(hq => UnitMover.FlatDistance(hq, spot));
                flat.Sort();
                offered.Add((1f - (flat[0] / flat[sharers - 1]), spot with { Y = GroundHeightAt(spot) }));
            }
        }

        // The ways are only looked for to the best of them as the crow flies.
        offered.Sort(static (a, b) => a.Gap.CompareTo(b.Gap));
        List<(Vector3 Place, float[] Ways)> homes = [.. known];
        float apart = SimMath.Max(size.X, size.Y) * 0.25f;
        foreach ((float _, Vector3 spot) in offered)
        {
            if (homes.Count - known.Count < HomesWalkedTo && !homes.Exists(home => UnitMover.FlatDistance(home.Place, spot) < apart * 0.3f)
                && TrySampleNavMesh(spot, AnimalSpacing, out Vector3 place) && hasRoom(place) && WaysTo(place, hqs) is float[] ways && !float.IsPositiveInfinity(Most(ways)))
            {
                homes.Add((place, ways));
            }
        }

        List<Vector3> best = [];
        float least = float.PositiveInfinity;
        List<Vector3> chosen = [];
        Choose(0, [.. hqs.ConvertAll(_ => float.PositiveInfinity)]);
        return least <= mostUneven ? best : [];

        // Fewer than asked for are better than none.
        void Choose(int from, float[] nearest)
        {
            float uneven = chosen.Count == 0 ? float.PositiveInfinity : Most(nearest) / Least(nearest);
            if ((chosen.Count > best.Count && (!ratherFewer || uneven <= mostUneven)) || (chosen.Count == best.Count && uneven < least))
            {
                least = uneven;
                best = [.. chosen];
            }

            for (int i = from; i < homes.Count && chosen.Count < count; i++)
            {
                if (chosen.Exists(home => UnitMover.FlatDistance(home, homes[i].Place) < apart))
                {
                    continue;
                }

                chosen.Add(homes[i].Place);
                Choose(i + 1, Nearer(nearest, homes[i].Ways));
                chosen.RemoveAt(chosen.Count - 1);
            }
        }
    }

    /// <summary>For each Side the shorter of two ways.</summary>
    private static float[] Nearer(float[] nearest, float[] ways)
    {
        float[] nearer = new float[nearest.Length];
        for (int side = 0; side < nearer.Length; side++)
        {
            nearer[side] = SimMath.Min(nearest[side], ways[side]);
        }

        return nearer;
    }

    private bool HasRoomForAnimals(Vector3 place) => IsOpenGround(place, OpenGroundHalf);

    /// <summary>True on level ground with room to walk round whatever stands there, and what <paramref name="givesWay"/> doesn't count.</summary>
    private bool IsOpenGround(Vector3 place, float half, System.Predicate<DepositState>? givesWay = null)
    {
        if (Map?.Terrain.IsLevelArea(place, half, half) == false || IsOnWater(place, half, half))
        {
            return false;
        }

        foreach (DepositState deposit in _deposits.Touching(place, half, half))
        {
            Vector3 edge = ClosestEdgePoint(deposit.Position, deposit.Footprint, place);
            if (!deposit.IsDepleted && givesWay?.Invoke(deposit) != true && SimMath.Max(SimMath.Abs(edge.X - place.X), SimMath.Abs(edge.Z - place.Z)) < half)
            {
                return false;
            }
        }

        return !_buildings.Exists(building => DistanceToEdge(building, place) < half);
    }

    /// <summary>How long the way is from each HQ to beside <paramref name="place"/>; infinite where there is none.</summary>
    internal float[] WaysTo(Vector3 place, List<Vector3> hqs)
    {
        float[] ways = new float[hqs.Count];
        for (int i = 0; i < ways.Length; i++)
        {
            NavPath path = Pathfinder.FindPath(hqs[i], place);
            ways[i] = path.Corners.Count > 1 && UnitMover.FlatDistance(path.Corners[^1], place) < SameFoodWithin ? 0f : float.PositiveInfinity;
            for (int corner = 1; corner < path.Corners.Count; corner++)
            {
                ways[i] += UnitMover.FlatDistance(path.Corners[corner - 1], path.Corners[corner]);
            }
        }

        return ways;
    }

    private static float Least(IReadOnlyList<float> ways)
    {
        float least = float.PositiveInfinity;
        foreach (float way in ways)
        {
            least = SimMath.Min(least, way);
        }

        return least;
    }

    private static float Most(IReadOnlyList<float> ways)
    {
        float most = 0f;
        foreach (float way in ways)
        {
            most = SimMath.Max(most, way);
        }

        return most;
    }
}
