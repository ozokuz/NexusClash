using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Whose buildings a falling Deposit flattens (ADR 0054). Every player loses one to a Storm, of about the same worth, or nobody does (<see cref="EvenLoss"/>). That is settled with the rings. Whoever builds in a
/// ring they were told of does so at their own risk; what they built there before they could know is spared, and the piece breaks up on it.
/// </summary>
public sealed partial class Match
{
    /// <summary>A Good nobody trades counts as much as this many Credits towards the worth of a building.</summary>
    private const int UntradedGoodWorth = 10;

    /// <summary>Buildings that stood in a ring before their Side could know of it: no Deposit flattens them.</summary>
    private readonly List<EntityId> _spared = [];

    /// <summary>Workers who were sent to stake a place in a ring that their Side knew of.</summary>
    private readonly List<EntityId> _daring = [];

    /// <summary>A place chosen for a Deposit of the next Storm, near the HQ of <paramref name="Side"/>.</summary>
    /// <param name="IsPromised">True for what every Storm brings each Side.</param>
    /// <param name="Hits">The building it is meant to flatten; none for one that lies on nobody's.</param>
    private readonly record struct ChosenRing(int Kind, SideId Side, Vector3 Place, bool IsPromised, EntityId Hits = default);

    private readonly record struct Target(EntityId Building, Vector3 Place, float Way, float Worth);

    /// <summary>
    /// <paramref name="chosen"/>, whose places chance has chosen, with the losses made even. Those that lie on nobody's building stay. The others are laid again: one of each Side's on one of its buildings, if everybody
    /// is to lose one, and all the rest beside everybody's.
    /// </summary>
    private List<ChosenRing> Balanced(ComingDepositsRecord rules, List<(SideId Side, Vector3 Hq)> homes, List<ChosenRing> chosen, MatchRandom random)
    {
        HashSet<SideId> hit = [];
        List<int> rounds = [];
        for (int first = 0; first < chosen.Count; first += homes.Count)
        {
            bool lies = false;
            for (int i = first; i < first + homes.Count; i++)
            {
                NavFootprint ring = new(chosen[i].Place, FillOf(chosen[i].Kind).Footprint);
                foreach (BuildingState building in _buildings)
                {
                    if (building.IsAlive && building.Side != SideId.Neutral && !IsOutOfPlay(building.Side) && IsUnderRing(building, ring))
                    {
                        lies = true;
                        hit.Add(building.Side);
                    }
                }
            }

            if (lies)
            {
                rounds.Add(first);
            }
        }

        bool everybodyLoses = EvenLoss.HitsEverybody(hit.Count, homes.Count, random);

        // From the last on, so that the places of those before stay where they are in the list.
        for (int round = rounds.Count - 1; round >= 0; round--)
        {
            int first = rounds[round];
            ChosenRing[] old = [.. chosen.GetRange(first, homes.Count)];
            chosen.RemoveRange(first, homes.Count);
            if (everybodyLoses && OnOneOfEach(rules, old[0].Kind, homes, chosen, random) is { } targets)
            {
                everybodyLoses = false;
                chosen.InsertRange(first, System.Array.ConvertAll(old, ring => ring with { Place = targets[HomeOf(ring)].Place, Hits = targets[HomeOf(ring)].Building }));
            }
            else if (PlacesOfKind(rules, old[0].Kind, old[0].IsPromised, mayHit: false, homes, chosen, random) is { } places)
            {
                chosen.InsertRange(first, System.Array.ConvertAll(old, ring => ring with { Place = places[HomeOf(ring)] }));
            }
        }

        return chosen;

        int HomeOf(ChosenRing ring) => homes.FindIndex(home => home.Side == ring.Side);
    }

    /// <summary>A ring of <paramref name="kind"/> on a building of each of <paramref name="homes"/>, of about the same worth and as far from its HQ; null when not everybody has one that may be hit.</summary>
    private List<Target>? OnOneOfEach(ComingDepositsRecord rules, int kind, List<(SideId Side, Vector3 Hq)> homes, List<ChosenRing> chosen, MatchRandom random)
    {
        List<List<Target>> offered = [];
        foreach ((SideId side, Vector3 hq) in homes)
        {
            List<Target> own = [];
            foreach (BuildingState building in _buildings)
            {
                if (building.IsAlive && building.Side == side && !building.IsUnderConstruction && !IsHq(building) && RingOn(rules, kind, building, hq, homes, chosen) is Target target)
                {
                    own.Add(target);
                }
            }

            if (own.Count == 0)
            {
                return null;
            }

            offered.Add(own);
        }

        return EvenLoss.OneEach(offered, target => target.Worth, (one, other) => UnitMover.FlatDistance(one.Place, other.Place) >= rules.ClearOfHq * 0.5f
            && SimMath.Max(one.Way, other.Way) <= SimMath.Max(1f, SimMath.Min(one.Way, other.Way)) * MostUnevenComing, random);
    }

    /// <summary>The ring of <paramref name="kind"/> over <paramref name="building"/>, if it may be hit: only it, as far from the HQ at <paramref name="hq"/> as any of a Storm, and nobody is cut off.</summary>
    private Target? RingOn(ComingDepositsRecord rules, int kind, BuildingState building, Vector3 hq, List<(SideId Side, Vector3 Hq)> homes, List<ChosenRing> chosen)
    {
        float flat = UnitMover.FlatDistance(building.Position, hq);
        if (flat < rules.ClearOfHq * 0.5f || flat > rules.FarFromHq + rules.ClearOfHq)
        {
            return null;
        }

        // Every place of the ring that still reaches the building, those nearest to its middle first.
        FillRecord fill = FillOf(kind);
        Vector2 reach = (fill.Footprint + building.Footprint) * 0.5f;
        List<Vector2> aside = [];
        for (float x = -(float)SimMath.Floor(reach.X); x <= reach.X; x += BuildGrid.CellSize)
        {
            for (float z = -(float)SimMath.Floor(reach.Y); z <= reach.Y; z += BuildGrid.CellSize)
            {
                aside.Add(new Vector2(x, z));
            }
        }

        aside.Sort((a, b) => a.LengthSquared() != b.LengthSquared() ? a.LengthSquared().CompareTo(b.LengthSquared()) : a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
        foreach (Vector2 by in aside)
        {
            Vector3 spot = SnapRing(fill, building.Position + new Vector3(by.X, 0f, by.Y));
            NavFootprint ring = new(spot, fill.Footprint);
            float away = UnitMover.FlatDistance(hq, spot);
            if (!IsUnderRing(building, ring) || _buildings.Exists(other => other.IsAlive && other != building && IsUnderRing(other, ring))
                || homes.Exists(other => other.Hq != hq && UnitMover.FlatDistance(other.Hq, spot) < away * MostUnevenComing)
                || !HasRoomForRing(rules, kind, spot, chosen, mayHit: true))
            {
                continue;
            }

            float way = WaysTo(spot, [hq])[0];
            if (way <= rules.FarFromHq * MostUnevenComing)
            {
                return new Target(building.Id, spot, way, WorthOf(building));
            }
        }

        return null;
    }

    /// <summary>What <paramref name="building"/> cost, in Credits as far as its Goods have a price.</summary>
    private float WorthOf(BuildingState building)
    {
        float worth = 1f;
        foreach (GoodAmount amount in BillOf(building))
        {
            int price = Definitions.GetGood(amount.Good).Price;
            worth += amount.Amount * (price > 0 ? price : UntradedGoodWorth);
        }

        return worth;
    }

    /// <summary>Notes for each Side that hears of a ring now what it has in there: nobody could warn it.</summary>
    private void TellOfRings()
    {
        for (int i = 0; i < _coming.Count; i++)
        {
            ComingDeposit coming = _coming[i];
            foreach (SideId side in _sides)
            {
                int bit = 1 << (int)side;
                if ((coming.Told & bit) != 0 || !KnowsComing(side, coming))
                {
                    continue;
                }

                coming = _coming[i] = coming with { Told = coming.Told | bit };
                NavFootprint ring = RingOf(coming);
                foreach (BuildingState building in _buildings)
                {
                    if (coming.Storm > 0 && building.IsAlive && building.Side == side && building.Id != coming.Hits && !IsOutOfPlay(side) && IsUnderRing(building, ring) && !_spared.Contains(building.Id))
                    {
                        _spared.Add(building.Id);
                    }
                }
            }
        }

        if (_coming.Count == 0)
        {
            _spared.Clear();
            _daring.Clear();
        }
    }

    /// <summary>True when a building of <paramref name="side"/> there would stand in a ring it knows of.</summary>
    private bool IsInKnownRing(SideId side, Vector3 position, float halfX, float halfZ) =>
        _coming.Exists(coming => KnowsComing(side, coming) && PlacementPreview.FootprintsOverlap(position, halfX, halfZ, coming.Place, FillOf(coming.Kind).Footprint));
}
