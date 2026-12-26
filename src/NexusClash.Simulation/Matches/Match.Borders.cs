using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>One straight piece of a Side's border, from one stone to the next.</summary>
public readonly record struct BorderStretch(Vector3 From, Vector3 To);

/// <summary>
/// Borders (<see cref="BorderRecord"/>). Stones only mark them: nobody is kept out. A line means nothing where it runs nearer to the HQ of whoever crosses it than to that of its own Side, so
/// nobody can draw one round somebody else's home.
/// </summary>
public sealed partial class Match
{
    /// <summary>Where each Unit of <see cref="_movingUnits"/> stood before it moved this tick; empty while nobody has a border.</summary>
    private readonly List<Vector3> _placesBefore = [];

    /// <summary>The border of <paramref name="side"/>, stretch by stretch; empty without one.</summary>
    internal List<BorderStretch> BorderOf(SideId side)
    {
        List<BorderStretch> stretches = [];
        BuildingState? last = null;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side != side || !building.IsOperational || Definitions.GetBuilding(building.Definition).KnowHow?.Border is not BorderRecord border)
            {
                continue;
            }

            if (last != null && UnitMover.FlatDistance(last.Position, building.Position) <= border.Reach)
            {
                stretches.Add(new BorderStretch(last.Position, building.Position));
            }

            last = building;
        }

        return stretches;
    }

    /// <summary>True for a while after <paramref name="side"/> was warned.</summary>
    internal bool IsBorderCrossed(SideId side)
    {
        CustomsState? customs = CustomsOf(side);
        foreach (SideId other in customs == null ? [] : _sides)
        {
            if (customs!.QuietAbout(other) > _tick)
            {
                return true;
            }
        }

        return false;
    }

    private void RememberPlaces()
    {
        _placesBefore.Clear();
        if (!HasBorders())
        {
            return;
        }

        foreach (UnitState unit in _movingUnits)
        {
            _placesBefore.Add(unit.Position);
        }
    }

    private bool HasBorders()
    {
        foreach (BuildingState building in HasKnowHow ? _buildings : [])
        {
            if (Definitions.GetBuilding(building.Definition).KnowHow?.Border != null)
            {
                return true;
            }
        }

        return false;
    }

    private void WatchBorders()
    {
        foreach (SideId side in _placesBefore.Count == 0 ? [] : _sides)
        {
            List<BorderStretch> border = BorderOf(side);
            for (int i = 0; i < _placesBefore.Count && border.Count > 0; i++)
            {
                UnitState unit = _movingUnits[i];
                if (unit.IsAlive && unit.Side != SideId.Neutral && !AreAllies(side, unit.Side) && unit.Position != _placesBefore[i] && Crosses(border, _placesBefore[i], unit.Position)
                    && IsNearerHome(side, unit.Side, unit.Position) && Fog.IsVisibleTo(side, unit.Id))
                {
                    CrossBorder(side, unit);
                }
            }
        }
    }

    private void CrossBorder(SideId side, UnitState unit)
    {
        // Whoever has done it already can't blame the other for it.
        bool isFirst = IsFighter(unit) && _offers != null && !_offers.Of(side, unit.Side).HasCrossed && !_offers.Of(unit.Side, side).HasCrossed;
        if (isFirst)
        {
            _offers!.Of(side, unit.Side).HasCrossed = true;
        }

        ref long quiet = ref CustomsOf(side)!.QuietAbout(unit.Side);
        if (quiet <= _tick || isFirst)
        {
            quiet = _tick + QuietTicksOf(side);
            _tickEvents.Add(new BorderCrossed(_tick, side, unit.Position, unit.Side, IsFighter(unit), isFirst));
        }
    }

    private long QuietTicksOf(SideId side)
    {
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && Definitions.GetBuilding(building.Definition).KnowHow?.Border is BorderRecord border)
            {
                return TicksOf(border.QuietSeconds);
            }
        }

        return 0;
    }

    /// <summary>True for somebody who is there to fight. Workers of some Factions carry a weapon too, but not for that.</summary>
    private static bool IsFighter(UnitState unit) => unit is { Weapon: not null, Gathering: null };

    private bool IsNearerHome(SideId side, SideId other, Vector3 place) =>
        UnitMover.FlatDistance(HqPlaceOf(side), place) <= UnitMover.FlatDistance(HqPlaceOf(other), place);

    private static bool Crosses(List<BorderStretch> border, Vector3 from, Vector3 to)
    {
        foreach ((Vector3 a, Vector3 b) in border)
        {
            // Whoever stops right on the line is across it, so nobody crosses twice or not at all.
            if (SideOf(a, b, from) != SideOf(a, b, to) && SideOf(from, to, a) != SideOf(from, to, b))
            {
                return true;
            }
        }

        return false;

        static bool SideOf(Vector3 a, Vector3 b, Vector3 point) => ((b.X - a.X) * (point.Z - a.Z)) - ((b.Z - a.Z) * (point.X - a.X)) >= 0f;
    }

    /// <summary>Counts for <paramref name="side"/> when somebody armed of another Team stands where its HQ itself can see that far.</summary>
    private void LookFromHq(SideId side)
    {
        if (!WantsDeed(side, DeedKind.SeeEnemyFromHq) || !_buildingsById.TryGetValue(StartingHqOf(side), out BuildingState? hq) || !hq.IsAlive)
        {
            return;
        }

        float sight = Definitions.GetBuilding(hq.Definition).SightRange;
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && IsFighter(unit) && unit.Side != SideId.Neutral && !AreAllies(side, unit.Side) && UnitMover.FlatDistance(hq.Position, unit.Position) <= sight
                && Fog.IsVisibleTo(side, unit.Id))
            {
                NoteDeed(side, DeedKind.SeeEnemyFromHq, what: unit.Id.Value);
            }
        }
    }
}
