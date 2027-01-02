using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The special places of an Environment that has some (<see cref="EnvironmentRecord.Places"/>, ADR 0050). The match lays them when its Map is there, from the Map
/// seed, so they move nothing on it. Their pieces are Deposits of a fill like any other: whoever gathers from one works with care, and whoever clears it breaks it up
/// (<see cref="FillRecord.Rough"/>). A world without places holds and walks none of this.
/// </summary>
public sealed partial class Match
{
    /// <summary>The streams of chance of places begin here, after those of every kind of animal.</summary>
    private const int FirstPlaceStream = 1000;

    /// <summary>So many cells round each piece stay free of everything but the others, so that no place closes a way.</summary>
    private const int FreeCellsRoundPlace = 2;

    /// <summary>How many steps from the middle to each side the pieces of a place may stand, where others are in the way.</summary>
    private const int PlaceSteps = 3;

    /// <summary>A Map has none rather than one that lies so many times as far from one Side as from another.</summary>
    private const float MostUnevenPlaces = 1.75f;

    /// <summary>How many spots a place is offered that clears the ground round it. Little of a Map is so far from every Glade and every ground of an event.</summary>
    private const int ClearingPlacesOffered = 10 * HomesOffered;

    /// <summary>How often chance draws such places at most.</summary>
    private const int MostPlaceDraws = 8;

    /// <summary>The ways to them are even enough to stop drawing when the longest is at most so many times the shortest.</summary>
    private const float EvenPlaces = 1.2f;

    /// <summary>From the stream of chance of one draw to that of the next, more than there are kinds of places.</summary>
    private const int StreamsPerDraw = 20;

    private readonly List<SpecialPlaceState> _specialPlaces = [];

    /// <summary>Every special place of the match, also those that are used up.</summary>
    public IReadOnlyList<SpecialPlaceState> SpecialPlaces => _specialPlaces;

    /// <summary>Lays a place of the Environment round <paramref name="center"/>: how a test or a screenshot stages it.</summary>
    public SpecialPlaceState StagePlace(DefinitionId place, Vector3 center)
    {
        for (int kind = 0; kind < Environment.Places.Count; kind++)
        {
            if (Environment.Places[kind].Id == place)
            {
                return LayPlace(kind, center);
            }
        }

        throw new System.ArgumentException($"This Environment has no place \"{place}\".", nameof(place));
    }

    private void LayPlaces()
    {
        List<Vector3> hqs = Environment.Places.Count > 0 ? HqPlaces() : [];
        NavFootprint[] kept = Environment.Places.Count > 0 ? [.. EventGroundFootprints(), .. GladeGrounds()] : [];
        for (int kind = 0; kind < Environment.Places.Count; kind++)
        {
            SpecialPlaceRecord place = Environment.Places[kind];
            foreach (Vector3 center in ChooseCenters(place, kind, hqs, kept))
            {
                LayPlace(kind, center);
            }
        }

        // Where a place melted the snow away there may be a shorter way for some, so what was as far for everybody isn't any more.
        if (Map is GeneratedMap map && _specialPlaces.Exists(place => Environment.Places[place.Kind].ClearsWithin > 0f))
        {
            ChooseLandings(map, isAnew: true);
        }
    }

    /// <summary>
    /// Where the places of <paramref name="kind"/> come. One that clears the ground round it has few spots left and opens new ways, so chance draws until every place is there and, with that ground clear, the
    /// ways are about even; of several draws the one with the most places counts, and then the one with the most even ways.
    /// </summary>
    private List<Vector3> ChooseCenters(SpecialPlaceRecord place, int kind, List<Vector3> hqs, NavFootprint[] kept)
    {
        int count = place.PerTwoSides * ((hqs.Count + 1) / 2);
        if (place.ClearsWithin <= 0f)
        {
            return FindFairHomes(place.ClearOfHq, FirstPlaceStream + kind, hqs, count, [], spot => HasRoomForPlace(place, kept, spot), MostUnevenPlaces);
        }

        List<Vector3> best = [];
        float least = float.PositiveInfinity;
        for (int draw = 0; draw < MostPlaceDraws && (best.Count < count || least > EvenPlaces); draw++)
        {
            List<Vector3> drawn = FindFairHomes(
                place.ClearOfHq, FirstPlaceStream + kind + (draw * StreamsPerDraw), hqs, count, [], spot => HasRoomForPlace(place, kept, spot), MostUnevenPlaces, ClearingPlacesOffered, ratherFewer: true);
            if (drawn.Count > 0 && drawn.Count >= best.Count && UnevenOnceCleared(place, drawn, hqs) is float uneven && (drawn.Count > best.Count || uneven < least))
            {
                (best, least) = (drawn, uneven);
            }
        }

        return best;
    }

    /// <summary>How many times the shortest of the ways from <paramref name="hqs"/> to the nearest of <paramref name="centers"/> the longest is once the ground round those is clear. Nothing is cleared for it.</summary>
    private float UnevenOnceCleared(SpecialPlaceRecord place, List<Vector3> centers, List<Vector3> hqs)
    {
        List<DepositState> cleared = [];
        foreach (Vector3 center in centers)
        {
            foreach (DepositState piece in _deposits.Near(center, place.ClearsWithin))
            {
                if (!piece.IsDepleted && GivesWayTo(place, center, piece) && Pathfinder.RemoveFootprint(piece.Id))
                {
                    cleared.Add(piece);
                }
            }
        }

        Pathfinder.ApplyChanges();
        float[] nearest = [.. hqs.ConvertAll(_ => float.PositiveInfinity)];
        foreach (Vector3 center in centers)
        {
            nearest = Nearer(nearest, WaysTo(center, hqs));
        }

        foreach (DepositState piece in cleared)
        {
            Pathfinder.SetFootprint(piece.Id, FootprintOf(piece));
        }

        Pathfinder.ApplyChanges();
        return Most(nearest) / Least(nearest);
    }

    /// <summary>True where every piece of <paramref name="place"/> has room round <paramref name="center"/>. One that clears the ground round it also keeps that ground, and its pieces, off those <paramref name="kept"/> for Glades and events.</summary>
    private bool HasRoomForPlace(SpecialPlaceRecord place, NavFootprint[] kept, Vector3 center)
    {
        if (place.ClearsWithin > 0f && System.Array.Exists(kept, ground => UnitMover.FlatDistance(ClosestEdgePoint(ground.Center, ground.Size, center), center) < place.ClearsWithin))
        {
            return false;
        }

        List<Vector3> spots = SpotsOf(place, center);
        float half = Environment.FindFill(place.Fill)!.Footprint.X * 0.5f;
        return spots.Count == place.Pieces + place.RoundPieces
            && (place.ClearsWithin <= 0f || !spots.Exists(spot => System.Array.Exists(kept, ground => PlacementPreview.FootprintsOverlap(spot, half, half, ground.Center, ground.Size))));
    }

    private SpecialPlaceState LayPlace(int kind, Vector3 center)
    {
        SpecialPlaceRecord record = Environment.Places[kind];
        SpecialPlaceState place = new(kind, center with { Y = GroundHeightAt(center) });
        List<Vector3> spots = SpotsOf(record, center);
        ClearGroundOf(record, center);
        foreach (Vector3 spot in spots)
        {
            FillRecord fill = Environment.FindFill(place.Parts.Count < record.Pieces ? record.Fill : record.RoundFill)!;
            place.Parts.Add(CreateFill(fill, spot with { Y = GroundHeightAt(spot) }, fill.UsualDensity).Id);
        }

        _specialPlaces.Add(place);
        Pathfinder.ApplyChanges();
        return place;
    }

    /// <summary>Takes what covers the Map off the ground that <paramref name="place"/> round <paramref name="center"/> keeps free.</summary>
    private void ClearGroundOf(SpecialPlaceRecord place, Vector3 center)
    {
        foreach (DepositState piece in place.ClearsWithin > 0f ? _deposits.Near(center, place.ClearsWithin) : [])
        {
            if (!piece.IsDepleted && GivesWayTo(place, center, piece))
            {
                Extract(piece, piece.RemainingYield);
                _leaving.Remove(piece.Id);
                Pathfinder.RemoveFootprint(piece.Id);
            }
        }
    }

    /// <summary>True for a piece of what covers the Map that doesn't stand where <paramref name="place"/> round <paramref name="center"/> is.</summary>
    private bool GivesWayTo(SpecialPlaceRecord place, Vector3 center, DepositState piece) =>
        IsOfCover(piece) && UnitMover.FlatDistance(piece.Position, center) <= place.ClearsWithin;

    private bool IsOfCover(DepositState piece) => piece.Fill is FillRecord fill && (fill.Id == Environment.Fills[0].Id || fill.Among != null);

    /// <summary>True where a place lets nothing of what covers the Map come back.</summary>
    private bool IsKeptClearByPlace(Vector3 position)
    {
        foreach (SpecialPlaceState place in _specialPlaces)
        {
            if (UnitMover.FlatDistance(place.Position, position) <= Environment.Places[place.Kind].ClearsWithin)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>From one piece to the next: one cell stays free between them.</summary>
    private static float StepOf(FillRecord fill) => fill.Footprint.X + MapTerrain.CellSize;

    /// <summary>Where the pieces of <paramref name="place"/> have room round <paramref name="center"/>, the nearest to it first: one cell apart, and clear of everything else. Fewer than it has where there is no more room.</summary>
    private List<Vector3> SpotsOf(SpecialPlaceRecord place, Vector3 center)
    {
        FillRecord fill = Environment.FindFill(place.Fill)!;
        Vector3 middle = BuildGrid.SnapFootprint(center, fill.Footprint);
        float half = (fill.Footprint.X * 0.5f) + (FreeCellsRoundPlace * MapTerrain.CellSize);
        float step = StepOf(fill);
        List<Vector3> spots = [];
        System.Predicate<DepositState> givesWay = piece => GivesWayTo(place, center, piece);
        if (!IsOpenGround(middle, half, givesWay))
        {
            return spots;
        }

        int reach = (int)(PlaceSteps * step);
        List<Vector3> offsets = [];
        for (int x = -reach; x <= reach; x++)
        {
            for (int z = -reach; z <= reach; z++)
            {
                offsets.Add(new Vector3(x, 0f, z) * MapTerrain.CellSize);
            }
        }

        // Of two as near, the one further east and then north, for the same place on every machine.
        offsets.Sort(static (a, b) => (SimMath.LengthSquared(a), -a.X, -a.Z).CompareTo((SimMath.LengthSquared(b), -b.X, -b.Z)));
        int island = Pathfinder.IslandAt(middle);
        foreach (Vector3 offset in offsets)
        {
            Vector3 spot = middle + offset;
            if (spots.Count == place.Pieces + place.RoundPieces)
            {
                break;
            }

            if (spots.TrueForAll(other => SimMath.Max(SimMath.Abs(other.X - spot.X), SimMath.Abs(other.Z - spot.Z)) >= step) && IsOpenGround(spot, half, givesWay)
                && (Pathfinder.IslandAt(spot) is int on && (on == island || (on == 0 && place.ClearsWithin > 0f))))
            {
                spots.Add(spot);
            }
        }

        return spots;
    }

    /// <summary>Somebody took something out of <paramref name="piece"/> with care. That may wake the guard of its place, once; with the last of it lies there what was inside.</summary>
    private void NoteTakenApart(DepositState piece)
    {
        if (PlaceOf(piece) is not SpecialPlaceState place)
        {
            return;
        }

        SpecialPlaceRecord record = Environment.Places[place.Kind];
        if (!place.IsTouched)
        {
            place.IsTouched = true;
            WakeGuard(place, record.Guard);
        }

        if (!place.IsTorn && place.Parts.TrueForAll(id => GetDeposit(id).IsDepleted))
        {
            foreach (GoodAmount found in record.Find)
            {
                DropPile(found.Good, piece.Position, found.Amount, record.FindSeconds);
            }
        }
    }

    private void NoteBrokenUp(DepositState piece)
    {
        if (PlaceOf(piece) is SpecialPlaceState place)
        {
            place.IsTorn = true;
        }
    }

    private SpecialPlaceState? PlaceOf(DepositState piece) => piece.Fill == null || _specialPlaces.Count == 0 ? null : _specialPlaces.Find(place => place.Parts.Contains(piece.Id));

    private void WakeGuard(SpecialPlaceState place, PlaceGuardRecord? guard)
    {
        // Whether it wakes is nobody's to know before, so it follows from the Event seed.
        if (guard == null || MatchRandom.ForAnimals(Settings.EventSeed, FirstPlaceStream + _specialPlaces.IndexOf(place)).NextDouble() * 100 >= guard.ChancePercent)
        {
            return;
        }

        float beside = StepOf(Environment.FindFill(Environment.Places[place.Kind].Fill)!) * 2f;
        Vector3 spot = TrySampleNavMesh(place.Position + new Vector3(beside, 0f, 0f), beside, out Vector3 sampled) ? sampled : place.Position;
        spot = spot with { Y = GroundHeightAt(spot) };
        SpawnNeutral(guard.Unit, spot, NeutralGoal.Guard(guard.Radius, guard.Reach, spot));
    }

    private void WalkPlaces(IStateWalker walker)
    {
        if (Environment.Places.Count > 0)
        {
            WalkList(walker, _specialPlaces, place =>
            {
                SpecialPlaceState walked = place ?? new SpecialPlaceState();
                walked.Walk(walker);
                return walked;
            });
        }
    }
}
