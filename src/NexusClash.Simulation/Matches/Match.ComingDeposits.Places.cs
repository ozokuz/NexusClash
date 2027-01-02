using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Where Deposits come down. What a Storm brings is shared out: in every Storm each Side gets the same kinds, each about as far from its HQ as that of any other and nearer to it than to any other HQ. What comes at
/// fixed times or with a shock lies where every Side has about as far to it. A ring may lie on roads and Units, but on no HQ, no Deposit and no ground that is kept for something, and it cuts nobody off. On players' buildings see Match.ComingDeposits.Losses.cs.
/// </summary>
public sealed partial class Match
{
    /// <summary>The streams of chance for places that are as far for everybody begin here, after those of animals and special places.</summary>
    private const int FirstComingStream = 2000;

    /// <summary>How many places near an HQ are looked at for each Deposit, and to how many of them for the way.</summary>
    private const int ComingPlacesOffered = 240;
    private const int ComingPlacesWalkedTo = 12;

    /// <summary>How often others are tried where the ways of one kind would differ too much. Then it stays away from everybody.</summary>
    private const int ComingTries = 6;
    private const int PromisedTries = 5;

    /// <summary>The longest of the ways of the Sides to one kind of a Storm is at most so many times the shortest. What every Storm brings for sure comes even where that can't be.</summary>
    private const float MostUnevenComing = 1.4f;

    /// <summary>So much free ground lies round a ring, in metres. Only what fills the Map may be nearer: whoever can walk to the ring gets to what stands there.</summary>
    private const float FreeRoundRing = 1f;

    private Vector3 SnapRing(FillRecord fill, Vector3 place) => BuildGrid.SnapFootprint(place, fill.Footprint);

    /// <summary>What Storm number <paramref name="storm"/> brings, in the order it comes down: for each kind it has, one for every Side.</summary>
    private List<ChosenRing> ChooseForEachSide(ComingDepositsRecord rules, int storm)
    {
        var random = MatchRandom.ForComingDeposits(Settings.EventSeed, storm);
        List<(SideId Side, Vector3 Hq)> homes = [];
        foreach (SideId side in _sides)
        {
            if (!IsOutOfPlay(side) && _buildings.Exists(building => building.Side == side && building.IsAlive && IsHq(building)))
            {
                homes.Add((side, HqPlaceOf(side)));
            }
        }

        List<ChosenRing> chosen = [];
        if (homes.Count == 0)
        {
            return chosen;
        }

        // What every Storm brings comes first, and isn't given up as soon.
        List<int> kinds = KindsForEachSide(rules, SimMath.Max(1, (int)SimMath.Round((float)rules.PerStorm / homes.Count)), random);
        int promised = rules.Kinds.Sum(each => each.ForEachSide);
        for (int next = 0; next < kinds.Count; next++)
        {
            int kind = kinds[next];
            bool isPromised = next < promised;
            if (PlacesOfKind(rules, kind, isPromised, mayHit: true, homes, chosen, random) is not { } places)
            {
                continue;
            }

            // Nobody always has the first of a kind.
            for (int i = 0; i < homes.Count; i++)
            {
                int turn = (i + storm) % homes.Count;
                chosen.Add(new ChosenRing(kind, homes[turn].Side, places[turn], isPromised));
            }
        }

        return Balanced(rules, homes, chosen, random);
    }

    /// <summary>Places for one of <paramref name="kind"/> for each of <paramref name="homes"/>; null where none are even enough, unless it <paramref name="isPromised"/>.</summary>
    /// <param name="mayHit">False to keep away from everybody's buildings.</param>
    private List<Vector3>? PlacesOfKind(ComingDepositsRecord rules, int kind, bool isPromised, bool mayHit, List<(SideId Side, Vector3 Hq)> homes, List<ChosenRing> chosen, MatchRandom random)
    {
        (List<Vector3>? places, float uneven) = (null, float.PositiveInfinity);
        for (int attempt = 0; attempt < (isPromised ? ComingTries * PromisedTries : ComingTries) && uneven > MostUnevenComing; attempt++)
        {
            float way = rules.NearHq + ((rules.FarFromHq - rules.NearHq) * (float)random.NextDouble());
            if (TryShareOut(rules, kind, way, mayHit, homes, chosen, random) is ({ } found, var ratio) && ratio < uneven)
            {
                (places, uneven) = (found, ratio);
            }
        }

        return uneven > MostUnevenComing && !isPromised ? null : places;
    }

    private static List<int> KindsForEachSide(ComingDepositsRecord rules, int count, MatchRandom random)
    {
        List<int> kinds = [];
        int weights = 0;
        for (int kind = 0; kind < rules.Kinds.Count; kind++)
        {
            weights += rules.Kinds[kind].Weight;
            for (int i = 0; i < rules.Kinds[kind].ForEachSide; i++)
            {
                kinds.Add(kind);
            }
        }

        while (kinds.Count < count && weights > 0)
        {
            kinds.Add(DrawKind(rules, weights, random));
        }

        return kinds;
    }

    private static int DrawKind(ComingDepositsRecord rules, int weights, MatchRandom random)
    {
        int drawn = random.Next(0, weights);
        int kind = 0;
        while (drawn >= rules.Kinds[kind].Weight)
        {
            drawn -= rules.Kinds[kind++].Weight;
        }

        return kind;
    }

    /// <summary>A place for one of <paramref name="kind"/> near each of <paramref name="homes"/>, each about <paramref name="way"/> metres to walk from it, and how many times the longest of these ways is the shortest; null when somebody has none.</summary>
    private (List<Vector3> Places, float Uneven)? TryShareOut(ComingDepositsRecord rules, int kind, float way, bool mayHit, List<(SideId Side, Vector3 Hq)> homes, List<ChosenRing> chosen, MatchRandom random)
    {
        List<Vector3> places = [];
        List<float> ways = [];
        foreach ((SideId _, Vector3 hq) in homes)
        {
            (Vector3 best, float length) = (default, float.PositiveInfinity);
            int walked = 0;
            for (int i = 0; i < ComingPlacesOffered && walked < ComingPlacesWalkedTo; i++)
            {
                // The way is mostly somewhat longer than the crow flies.
                float flat = way * (0.55f + (0.45f * (float)random.NextDouble()));
                float turn = (float)random.NextDouble() * 2f * (float)SimMath.Pi;
                Vector3 spot = SnapRing(FillOf(kind), hq + (SimMath.Direction(turn) * flat));
                if (homes.Exists(other => other.Hq != hq && UnitMover.FlatDistance(other.Hq, spot) < flat * MostUnevenComing)
                    || places.Exists(other => UnitMover.FlatDistance(other, spot) < rules.ClearOfHq * 0.5f) || !HasRoomForRing(rules, kind, spot, chosen, mayHit))
                {
                    continue;
                }

                walked++;
                float found = WaysTo(spot, [hq])[0];
                if (SimMath.Abs(found - way) < SimMath.Abs(length - way))
                {
                    (best, length) = (spot, found);
                    if (SimMath.Abs(length - way) < way * 0.1f)
                    {
                        break;
                    }
                }
            }

            if (float.IsPositiveInfinity(length))
            {
                return null;
            }

            places.Add(best);
            ways.Add(length);
        }

        return (places, Most(ways) / SimMath.Max(1f, Least(ways)));
    }

    /// <summary><paramref name="count"/> places to which every Side has about as far, with what comes there. Fewer where there are no more.</summary>
    private List<(int Kind, Vector3 Place)> ChooseForEverybody(ComingDepositsRecord rules, int number, int count)
    {
        var random = MatchRandom.ForComingDeposits(Settings.EventSeed, -1 - number);
        int weights = 0;
        foreach (ComingKindRecord kind in rules.Kinds)
        {
            weights += kind.Weight;
        }

        List<Vector3> hqs = [];
        foreach (SideId side in _sides)
        {
            if (!IsOutOfPlay(side))
            {
                hqs.Add(HqPlaceOf(side));
            }
        }

        List<(int Kind, Vector3 Place)> chosen = [];
        if (weights == 0 || hqs.Count == 0 || Map == null)
        {
            return chosen;
        }

        int largest = 0;
        for (int kind = 1; kind < rules.Kinds.Count; kind++)
        {
            largest = FillOf(kind).FootprintCells > FillOf(largest).FootprintCells ? kind : largest;
        }

        foreach (Vector3 place in FindFairHomes(rules.ClearOfHq, FirstComingStream + number, hqs, count, [], spot => HasRoomForRing(rules, largest, SnapRing(FillOf(largest), spot), [], mayHit: false)))
        {
            int kind = DrawKind(rules, weights, random);
            chosen.Add((kind, SnapRing(FillOf(kind), SnapRing(FillOf(largest), place))));
        }

        return chosen;
    }

    private bool HasRoomForRing(ComingDepositsRecord rules, int kind, Vector3 place, List<ChosenRing> chosen, bool mayHit)
    {
        Vector2 size = FillOf(kind).Footprint;
        float half = (size.X * 0.5f) + FreeRoundRing;
        NavFootprint ring = new(place, size);
        if (!IsClearOfHqs(place, rules.ClearOfHq) || Map?.Terrain.IsLevelArea(place, half, half) == false || IsOnWater(place, half, half)
            || OverlapsPlace(place, half, half) || IsKeptClearByPlace(place) || _glades.Exists(glade => PlacementPreview.FootprintsOverlap(place, half, half, glade.Screen.Position, new Vector2(glade.Screen.Cells * BuildGrid.CellSize)))
            || chosen.Exists(other => IsNear(other.Place)) || _coming.Exists(other => IsNear(other.Place)))
        {
            return false;
        }

        foreach (DepositState deposit in _deposits.Touching(place, half, half))
        {
            float room = deposit.IsInMapFill ? size.X * 0.5f : half;
            if (!deposit.IsDepleted && PlacementPreview.FootprintsOverlap(place, room, room, deposit.Position, deposit.Footprint))
            {
                return false;
            }
        }

        // Nobody's buildings belong to nobody who could take the hit, and where nothing falls with force it needs the ground free. Those of players who are out count for nobody any more.
        bool mayHitAny = rules.Impact is { BuildingHarm: > 0 };
        if (_buildings.Exists(building => building.IsAlive && (building.Side == SideId.Neutral || !mayHitAny || IsHq(building) || (!mayHit && !IsOutOfPlay(building.Side))) && IsUnderRing(building, ring)))
        {
            return false;
        }

        return CanWalkRound(ring) || !ShutsAnybodyIn(ring);

        bool IsNear(Vector3 other) => UnitMover.FlatDistance(other, place) < size.X + (2f * FreeRoundRing) + 2f;
    }
}
