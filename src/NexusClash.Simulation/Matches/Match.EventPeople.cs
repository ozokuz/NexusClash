using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>What Map events of open country ask about people: who is near a place, who attacked whom, and which way leads across the Map past everybody's home alike.</summary>
public sealed partial class Match
{
    /// <summary>How many ways across the Map are looked at.</summary>
    private const int WaysAcross = 12;

    /// <summary>How far apart the places are that <see cref="IEventHost.PlaceWithinReach"/> looks at, in metres.</summary>
    private const float ReachStep = 2f;

    IReadOnlyList<PersonNear> IEventHost.PeopleNear(Vector3 at, float radius)
    {
        List<PersonNear> near = [];
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && !unit.IsFlat && unit.Side != SideId.Neutral && UnitMover.FlatDistance(unit.Position, at) <= radius)
            {
                near.Add(new PersonNear(unit.Id, unit.Side, unit.Hero != null, unit.Weapon != null));
            }
        }

        return near;
    }

    int IEventHost.FreeBedsOf(SideId side) => SimMath.Max(0, ((UnitCapOf(side) * UnitRecord.WholePlace) - HalfPlacesUsedBy(side)) / UnitRecord.WholePlace);

    void IEventHost.HurryArrivals(SideId side)
    {
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsOperational && Definitions.GetBuilding(building.Definition).Arrivals is ArrivalRecord record)
            {
                building.Arrivals?.Hurry(record.Seconds);
            }
        }
    }

    EntityId? IEventHost.AttackerOf(EntityId walker) => _unitsById.TryGetValue(walker, out UnitState? unit) && unit.Neutral?.Attacker is { IsNone: false } attacker ? attacker : null;

    SideId? IEventHost.SideOf(EntityId unit) => SideOf(unit) is SideId side && side != SideId.Neutral ? side : null;

    void IEventHost.SetOn(EntityId guard, EntityId foe)
    {
        if (_unitsById.TryGetValue(guard, out UnitState? unit))
        {
            unit.Neutral!.Attacker = foe;
        }
    }

    IReadOnlyList<Vector3> IEventHost.WayAcross(Vector3 middle)
    {
        Vector2 half = ((Map?.Size ?? Settings.MapSize) * 0.5f) - new Vector2(2f);
        IReadOnlyList<Vector3> best = [middle, middle];
        float least = float.MaxValue;
        for (int i = 0; i < WaysAcross; i++)
        {
            Vector3 heading = Direction(i * SimMath.Pi / WaysAcross);
            if (EdgeFrom(middle, heading, half) is not Vector3 from || EdgeFrom(middle, -heading, half) is not Vector3 to)
            {
                continue;
            }

            (float nearest, float farthest) = (float.MaxValue, 0f);
            foreach (SideId side in _sides)
            {
                if (!IsOutOfPlay(side) && ((IEventHost)this).HomeOf(side) is Vector3 home)
                {
                    // How far a home lies beside the way.
                    float away = SimMath.Abs(((home.X - middle.X) * heading.Z) - ((home.Z - middle.Z) * heading.X));
                    (nearest, farthest) = (SimMath.Min(nearest, away), SimMath.Max(farthest, away));
                }
            }

            // As fair as there is, and of equally fair ones the one that keeps farthest from everybody.
            float unfair = farthest - nearest - (nearest * 0.1f);
            if (unfair < least)
            {
                (best, least) = ([from, middle, to], unfair);
            }
        }

        return best;
    }

    Vector3 IEventHost.PlaceWithinReach(Vector3 goal, Vector3 from)
    {
        if (!TrySampleNavMesh(from, WalkerSampleDistance, out Vector3 start))
        {
            return from;
        }

        int steps = (int)(UnitMover.FlatDistance(from, goal) / ReachStep);
        for (int i = 0; i < steps; i++)
        {
            if (TrySampleNavMesh(Vector3.Lerp(goal, start, (float)i / steps), WalkerSampleDistance, out Vector3 place) && Pathfinder.FindPath(start, place) is { IsComplete: true })
            {
                return place;
            }
        }

        return start;
    }

    /// <summary>The place at the edge of the Map from <paramref name="from"/> along <paramref name="heading"/> that one can walk to; null when there is none.</summary>
    private Vector3? EdgeFrom(Vector3 from, Vector3 heading, Vector2 half)
    {
        float along = SimMath.Min(heading.X == 0f ? float.MaxValue : ((heading.X > 0f ? half.X : -half.X) - from.X) / heading.X, heading.Z == 0f ? float.MaxValue : ((heading.Z > 0f ? half.Y : -half.Y) - from.Z) / heading.Z);
        return TrySampleNavMesh(from + (heading * along), WalkerSampleDistance, out Vector3 edge) && TrySampleNavMesh(from, WalkerSampleDistance, out Vector3 start) && Pathfinder.FindPath(start, edge) is { IsComplete: true } ? edge : null;
    }
}
