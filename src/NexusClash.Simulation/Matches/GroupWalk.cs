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

        return !IsSurelyCutOff(unit, start, place) && unit.Mover.TryValidateDestination(match, target, out point, out _, waitsAtGates: true);
    }

    /// <summary>
    /// True when a search from <paramref name="start"/> can only end too far from <paramref name="place"/>. Such a search looks through all the ground there is
    /// before it gives up, and among dense woods an army asked for hundreds (#334). A walk to other ground may still end near enough to count,
    /// and a shut gate may open: those are left to the search.
    /// </summary>
    private bool IsSurelyCutOff(UnitState unit, Place start, Place place)
    {
        ushort closed = match.ClosedTo(unit.Side);
        if (start.Island == 0 || place.Island == 0 || match.ClosedTo(unit) != closed)
        {
            return false;
        }

        if (closed != 0)
        {
            int open = match.Pathfinder.IslandAt(start.Point);
            int openPlace = match.Pathfinder.IslandAt(place.Point);
            if (open == 0 || openPlace == 0 || open == openPlace)
            {
                return false;
            }
        }

        return !match.Pathfinder.MayEndNear(start.Island, place.Point, match.Definitions.Rules.PathEndpointTolerance, closed);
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
            float radius = unit.Mover.StartSampleRadius(unit.Mover.SampleRadius);

            // In a channel that fills only those in it find a way, so islands say nothing there.
            start = !match.IsAheadOfFlow(unit.Position) ? Sample(unit.Position, radius, unit.Side)
                : match.TrySampleNavMesh(unit.Position, radius, out Vector3 sampled, match.ClosedTo(unit)) ? new Place(sampled, 0) : null;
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
