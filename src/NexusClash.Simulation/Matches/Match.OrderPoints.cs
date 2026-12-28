using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Where Orders send Units: points within reach of a footprint's edge (Stations, Construction
/// sites, Deposits), standoffs within weapon range of a target, and distinct slots for each
/// Unit of a group move. Every point is checked against the navmesh and a path to it.
/// </summary>
public sealed partial class Match
{
    /// <summary>The spacing a group Order uses: <paramref name="requested"/> when positive, else the rules', never under the rules' <see cref="MatchRulesRecord.MinimumGroupSpacing"/>.</summary>
    private float ResolveGroupSpacing(float requested) =>
        SimMath.Max(requested > 0f ? requested : Definitions.Rules.GroupDestinationSpacing, Definitions.Rules.MinimumGroupSpacing);

    /// <summary>The stopping distance a Move or Attack-move uses: <paramref name="requested"/> when positive, else the rules' <see cref="MatchRulesRecord.MoveStoppingDistance"/>.</summary>
    private float ResolveMoveStoppingDistance(float requested) =>
        requested > 0f ? requested : Definitions.Rules.MoveStoppingDistance;

    /// <summary>
    /// Validates sending Unit <paramref name="unit"/> to <paramref name="target"/>: the navmesh
    /// point there and the path to it, without moving it.
    /// </summary>
    public bool TryValidateDestination(EntityId unit, Vector3 target, out Vector3 sampled, out Vector3[]? path, float maxSampleDistance = -1f, bool waitsAtGates = false)
    {
        sampled = target;
        path = null;
        return _unitsById.TryGetValue(unit, out UnitState? state)
            && state.Mover.TryValidateDestination(this, target, out sampled, out path, maxSampleDistance, waitsAtGates);
    }

    /// <summary>The offsets around a group move's point that its Units are offered, nearest first.</summary>
    private List<Vector3> GroupCandidateOffsets(int unitCount, float spacing)
    {
        List<Vector3> offsets = new(SimMath.Max(unitCount * 3, 24));
        if (unitCount <= 4)
        {
            float r = spacing * 0.65f;
            for (int i = 0; i < unitCount; i++)
            {
                float angle = (float)(SimMath.Pi * 2.0) * i / unitCount + (float)(SimMath.Pi * 0.25);
                offsets.Add(new Vector3((float)SimMath.Cos(angle) * r, 0f, (float)SimMath.Sin(angle) * r));
            }
        }
        else
        {
            offsets.Add(Vector3.Zero);
        }

        for (int ring = 1; ring <= Definitions.Rules.OrderPointRings; ring++)
        {
            float radius = ring * spacing;
            int slotsInRing = SimMath.Max(6, ring * 6);
            for (int s = 0; s < slotsInRing; s++)
            {
                float angle = (float)(SimMath.Pi * 2.0) * s / slotsInRing + ring * 0.35f;
                offsets.Add(new Vector3((float)SimMath.Cos(angle) * radius, 0f, (float)SimMath.Sin(angle) * radius));
            }
        }

        return offsets;
    }

    /// <summary>
    /// The first offset slot around <paramref name="anchor"/> that <paramref name="unit"/> can
    /// reach and that keeps clear of every claimed one; else the anchor itself when reachable.
    /// </summary>
    private bool TryFindDistinctReachableSlot(
        GroupWalk walk,
        UnitState unit,
        Vector3 anchor,
        IReadOnlyList<Vector3> offsets,
        IReadOnlyList<Vector3> claimed,
        out Vector3 destination)
    {
        float minSeparationSquared = Definitions.Rules.OrderPointSeparation * Definitions.Rules.OrderPointSeparation;
        foreach (Vector3 offset in offsets)
        {
            if (walk.PlaceFor(unit, anchor + offset) is Vector3 place && IsDistinctFromAll(place, claimed, minSeparationSquared)
                && walk.CanReach(unit, anchor + offset, out destination))
            {
                return true;
            }
        }

        return walk.CanReach(unit, anchor, out destination);
    }

    private bool TryFindInteractionPoint(UnitState unit, Vector3 center, Vector2 footprint, float reach, out Vector3 point, out Vector3[]? path, int island = 0)
    {
        point = center;
        path = null;
        if (!unit.Mover.NavigationEnabled)
        {
            return false;
        }

        float halfX = footprint.X * 0.5f;
        float halfZ = footprint.Y * 0.5f;
        float sampleRadius = SimMath.Max(1.2f, unit.Mover.SampleRadius * 0.65f);
        float preferredAngle = PreferredAngle(unit.Position, center);
        float[] standoffs = [0.65f, 1.0f];
        foreach (float preferred in standoffs)
        {
            float standoff = SimMath.Min(preferred, reach - 0.1f);
            for (int i = 0; i < Definitions.Rules.OrderPointAngleSteps; i++)
            {
                Vector3 direction = Direction(preferredAngle, i);
                Vector3 edge = ProjectRayToBoxEdge(center, halfX, halfZ, direction);
                Vector3 candidate = new(edge.X + direction.X * standoff, edge.Y, edge.Z + direction.Z * standoff);
                if ((island != 0 && !IsOnIsland(unit, candidate, sampleRadius, island))
                    || !unit.Mover.TryValidateDestination(this, candidate, out Vector3 sampled, out Vector3[]? found, sampleRadius))
                {
                    continue;
                }

                Vector3 closest = ClosestEdgePoint(center, footprint, sampled);
                float dx = sampled.X - closest.X;
                float dz = sampled.Z - closest.Z;
                if (dx * dx + dz * dz <= (reach + 0.1f) * (reach + 0.1f))
                {
                    point = sampled;
                    path = found;
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>True when the navmesh near <paramref name="point"/> belongs to its part <paramref name="island"/>, so that a path from there surely gets to it.</summary>
    private bool IsOnIsland(UnitState unit, Vector3 point, float sampleRadius, int island)
    {
        ushort closed = ClosedTo(unit);
        return TrySampleNavMesh(point with { Y = GroundHeightAt(point) }, sampleRadius, out Vector3 near, closed) && Pathfinder.IslandAt(near, closed) == island;
    }

    /// <summary>
    /// A point <paramref name="unit"/> can walk to and hit <paramref name="target"/> from, nearest its
    /// own side first; <paramref name="maxAngles"/> limits how far round the target it looks.
    /// </summary>
    private bool TryFindAttackPoint(
        UnitState unit, TargetShape target, float weaponRange, out Vector3 point, [NotNullWhen(true)] out Vector3[]? path, int maxAngles = int.MaxValue)
    {
        point = Vector3.Zero;
        path = null;
        if (!unit.Mover.NavigationEnabled)
        {
            return false;
        }

        Vector3 center = target.Center;
        float preferredAngle = PreferredAngle(unit.Position, center);
        float sampleRadius = SimMath.Max(1.5f, unit.Mover.SampleRadius * 0.75f);
        float[] standoffs;
        if (weaponRange <= 2f)
        {
            standoffs = [SimMath.Max(0.55f, weaponRange - 0.55f), SimMath.Max(0.65f, weaponRange - 0.25f), SimMath.Max(0.65f, weaponRange - 0.1f)];
        }
        else
        {
            float maxStandoff = SimMath.Max(0.8f, weaponRange - 0.55f);
            float midStandoff = SimMath.Max(0.8f, weaponRange * 0.55f);
            float closeStandoff = SimMath.Min(1.25f, maxStandoff);
            standoffs = [maxStandoff, midStandoff, closeStandoff];
        }

        int angles = SimMath.Min(maxAngles, Definitions.Rules.OrderPointAngleSteps);
        foreach (float standoff in standoffs)
        {
            for (int i = 0; i < angles; i++)
            {
                Vector3 direction = Direction(preferredAngle, i);
                Vector3 edge = target.IsBox
                    ? ProjectRayToBoxEdge(center, target.Footprint.X * 0.5f, target.Footprint.Y * 0.5f, direction)
                    : new Vector3(center.X + direction.X * target.Radius, center.Y, center.Z + direction.Z * target.Radius);
                Vector3 candidate = new(edge.X + direction.X * standoff, edge.Y, edge.Z + direction.Z * standoff);
                if (!unit.Mover.TryValidateDestination(this, candidate, out Vector3 sampled, out Vector3[]? found, sampleRadius))
                {
                    continue;
                }

                if (target.DistanceToEdge(sampled) <= weaponRange + 0.05f)
                {
                    point = sampled;
                    path = found;
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>A live Unit, building or Cart by id, as a shape to reach or hit; false for a Unit nothing can hit now.</summary>
    private bool TryGetTarget(EntityId id, out TargetShape shape)
    {
        if (_unitsById.TryGetValue(id, out UnitState? unit) && unit.CanBeHit)
        {
            shape = new TargetShape(unit.Side, unit.Position, false, Vector2.Zero, unit.CollisionRadius);
            return true;
        }

        if (_buildingsById.TryGetValue(id, out BuildingState? building) && building.IsAlive && !IsLaidLow(building))
        {
            shape = new TargetShape(building.Side, building.Position, true, building.Footprint, 0f);
            return true;
        }

        if (_fleet is CartFleet fleet && fleet.Find(id) is CartState cart && !IsShelteredAt(cart.Position))
        {
            shape = new TargetShape(cart.Side, cart.Position, false, Vector2.Zero, fleet.Rules.Radius);
            return true;
        }

        if (FlyingBalloon(id) is Links.GoodsLink balloon)
        {
            shape = new TargetShape(balloon.Side, GroundUnder(balloon), false, Vector2.Zero, LinkRuleOf(balloon).BalloonRadius);
            return true;
        }

        shape = default;
        return false;
    }

    private static float PreferredAngle(Vector3 from, Vector3 center)
    {
        float dx = from.X - center.X;
        float dz = from.Z - center.Z;
        return dx * dx + dz * dz > 0.01f ? (float)SimMath.Atan2(dz, dx) : 0f;
    }

    /// <summary>The <paramref name="step"/>th direction tried around a target: the preferred one, then alternately either side of it.</summary>
    private Vector3 Direction(float preferredAngle, int step) => Direction(preferredAngle, step, Definitions.Rules.OrderPointAngleSteps);

    private static Vector3 Direction(float preferredAngle, int step, int steps)
    {
        int stepIndex = step == 0 ? 0 : (step % 2 == 1 ? (step + 1) / 2 : -(step / 2));
        float angle = preferredAngle + stepIndex * ((float)(SimMath.Pi * 2.0) / steps);
        return new Vector3((float)SimMath.Cos(angle), 0f, (float)SimMath.Sin(angle));
    }

    private static Vector3 ProjectRayToBoxEdge(Vector3 center, float halfX, float halfZ, Vector3 direction)
    {
        float absX = SimMath.Abs(direction.X);
        float absZ = SimMath.Abs(direction.Z);
        float tx = absX > 0.0001f ? halfX / absX : float.MaxValue;
        float tz = absZ > 0.0001f ? halfZ / absZ : float.MaxValue;
        float t = SimMath.Min(tx, tz);
        return new Vector3(center.X + direction.X * t, center.Y, center.Z + direction.Z * t);
    }

    private static bool IsDistinctFromAll(Vector3 candidate, IReadOnlyList<Vector3> claimed, float minSeparationSquared)
    {
        foreach (Vector3 other in claimed)
        {
            float dx = candidate.X - other.X;
            float dz = candidate.Z - other.Z;
            if (dx * dx + dz * dz < minSeparationSquared)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>A target's footprint: a box for a building, a circle for a Unit.</summary>
    private readonly record struct TargetShape(SideId Side, Vector3 Center, bool IsBox, Vector2 Footprint, float Radius)
    {
        public float DistanceToEdge(Vector3 point)
        {
            Vector3 edge;
            if (IsBox)
            {
                edge = ClosestEdgePoint(Center, Footprint, point);
            }
            else
            {
                float dx = point.X - Center.X;
                float dz = point.Z - Center.Z;
                float distanceSquared = dx * dx + dz * dz;
                if (distanceSquared <= Radius * Radius || distanceSquared < 0.00001f)
                {
                    return 0f;
                }

                float distance = SimMath.Sqrt(distanceSquared);
                edge = new Vector3(Center.X + dx / distance * Radius, Center.Y, Center.Z + dz / distance * Radius);
            }

            float ex = point.X - edge.X;
            float ez = point.Z - edge.Z;
            return SimMath.Sqrt(ex * ex + ez * ez);
        }
    }
}
