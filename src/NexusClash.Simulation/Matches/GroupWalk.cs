using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The questions one group move asks while its slots are handed out: where a slot lies on the navmesh, and whether a Unit gets there. It gives
/// the answers of <see cref="UnitMover.TryValidateDestination"/>, but looks each place up once and searches for a path only where the navmesh can't
/// tell. An army of 26 needs some 500 answers and 26 paths. Lives for one Order, while nothing moves.
/// </summary>
internal sealed class GroupWalk(Match match)
{
    private readonly Dictionary<(Vector3 Target, float Radius), Place?> _places = [];
    private readonly Dictionary<EntityId, Place?> _starts = [];

    /// <summary>The navmesh point where <paramref name="unit"/> would stand for a move to <paramref name="target"/>; null when there is none.</summary>
    public Vector3? PlaceFor(UnitState unit, Vector3 target) => unit.Mover.NavigationEnabled ? Find(unit, target)?.Point : null;

    /// <summary>True when <paramref name="unit"/> can walk to <paramref name="target"/>; <paramref name="point"/> is where it then stands.</summary>
    public bool CanReach(UnitState unit, Vector3 target, out Vector3 point)
    {
        point = target;
        if (!unit.Mover.NavigationEnabled || Find(unit, target) is not Place place || StartOf(unit) is not Place start)
        {
            return false;
        }

        if (start.Island != 0 && start.Island == place.Island)
        {
            point = place.Point;
            return true;
        }

        return unit.Mover.TryValidateDestination(match, target, out point, out _, waitsAtGates: true);
    }

    /// <summary>The way of <paramref name="unit"/> to a <paramref name="point"/> that <see cref="CanReach"/> gave.</summary>
    public Vector3[] PathTo(UnitState unit, Vector3 point) => match.FindPath(unit, StartOf(unit)?.Point ?? unit.Position, point);

    private Place? Find(UnitState unit, Vector3 target)
    {
        float radius = unit.Mover.SampleRadius;
        if (!_places.TryGetValue((target, radius), out Place? place))
        {
            place = Sample(target with { Y = match.GroundHeightAt(target) }, radius, unit.Side);
            _places.Add((target, radius), place);
        }

        return place;
    }

    private Place? StartOf(UnitState unit)
    {
        if (!_starts.TryGetValue(unit.Id, out Place? start))
        {
            start = Sample(unit.Position, unit.Mover.StartSampleRadius(unit.Mover.SampleRadius), unit.Side);
            _starts.Add(unit.Id, start);
        }

        return start;
    }

    private Place? Sample(Vector3 point, float radius, SideId side)
    {
        ushort closed = match.ClosedTo(side);
        return match.TrySampleNavMesh(point, radius, out Vector3 sampled, closed) ? new Place(sampled, match.Pathfinder.IslandAt(sampled, closed)) : null;
    }

    private readonly record struct Place(Vector3 Point, int Island);
}
