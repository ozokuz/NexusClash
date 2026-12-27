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

    /// <summary>
    /// What <see cref="BordersNow"/> found, and whose each of <see cref="BorderStones"/> was then and whether it stood. Views ask too, and at other times than the rules, so this may never
    /// be older than the stones. It follows from them, so it is no state.
    /// </summary>
    private readonly List<Border> _borders = [];
    private readonly List<(SideId Side, bool Stands)> _bordersFrom = [];

    /// <summary>The border of one Side, with the box round it, out of which nobody can cross it.</summary>
    private sealed class Border(SideId side)
    {
        public readonly List<BorderStretch> Stretches = [];

        public SideId Side => side;
        public Vector2 Low { get; private set; } = new(float.MaxValue);
        public Vector2 High { get; private set; } = new(float.MinValue);
        public BuildingState? Last { get; private set; }

        public void Add(BuildingState stone, float reach)
        {
            if (Last != null && UnitMover.FlatDistance(Last.Position, stone.Position) <= reach)
            {
                Stretches.Add(new BorderStretch(Last.Position, stone.Position));
            }

            Last = stone;
            Vector2 at = new(stone.Position.X, stone.Position.Z);
            (Low, High) = (Vector2.Min(Low, at), Vector2.Max(High, at));
        }

        /// <summary>True when both <paramref name="from"/> and <paramref name="to"/> are on the same outer side of the box.</summary>
        public bool IsFarFrom(Vector3 from, Vector3 to) =>
            (from.X < Low.X && to.X < Low.X) || (from.X > High.X && to.X > High.X) || (from.Z < Low.Y && to.Z < Low.Y) || (from.Z > High.Y && to.Z > High.Y);
    }

    /// <summary>The border of <paramref name="side"/>, stretch by stretch; empty without one.</summary>
    internal IReadOnlyList<BorderStretch> BorderOf(SideId side) => BordersNow().Find(border => border.Side == side)?.Stretches ?? [];

    private List<Border> BordersNow()
    {
        if (_borderStones != null && AreBordersCurrent(_borderStones))
        {
            return _borders;
        }

        _borders.Clear();
        _bordersFrom.Clear();
        foreach (BuildingState stone in BorderStones)
        {
            _bordersFrom.Add((stone.Side, stone.IsOperational));
            if (!stone.IsOperational)
            {
                continue;
            }

            Border? border = _borders.Find(each => each.Side == stone.Side);
            if (border == null)
            {
                _borders.Add(border = new Border(stone.Side));
            }

            border.Add(stone, Definitions.GetBuilding(stone.Definition).KnowHow!.Border!.Reach);
        }

        return _borders;
    }

    private bool AreBordersCurrent(List<BuildingState> stones)
    {
        for (int i = 0; i < stones.Count; i++)
        {
            if (_bordersFrom[i] != (stones[i].Side, stones[i].IsOperational))
            {
                return false;
            }
        }

        return true;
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
        if (BordersNow().Count == 0)
        {
            return;
        }

        foreach (UnitState unit in _movingUnits)
        {
            _placesBefore.Add(unit.Position);
        }
    }

    private void WatchBorders()
    {
        foreach (Border border in _placesBefore.Count == 0 ? [] : _borders)
        {
            for (int i = 0; i < _placesBefore.Count && border.Stretches.Count > 0; i++)
            {
                UnitState unit = _movingUnits[i];
                if (!border.IsFarFrom(_placesBefore[i], unit.Position) && unit.IsAlive && unit.Side != SideId.Neutral && !AreAllies(border.Side, unit.Side) && unit.Position != _placesBefore[i]
                    && Crosses(border.Stretches, _placesBefore[i], unit.Position) && IsNearerHome(border.Side, unit.Side, unit.Position) && Fog.IsVisibleTo(border.Side, unit.Id))
                {
                    CrossBorder(border.Side, unit);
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
            NoteBorderBroken(unit.Side);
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
        foreach (BuildingState stone in BorderStones)
        {
            if (stone.Side == side)
            {
                return TicksOf(Definitions.GetBuilding(stone.Definition).KnowHow!.Border!.QuietSeconds);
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
