using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Where Orders send Robots: points within reach of a footprint's edge (Stations, Construction
/// sites, Deposits), standoffs within weapon range of a target, and distinct slots for each
/// Robot of a group move. Every point is checked against the navmesh and a path to it.
/// </summary>
public sealed partial class Match
{
    private const float MinDistinctSeparation = 0.85f;
    private const int MaxCandidateRings = 5;
    private const int AngleSteps = 12;

    /// <summary>The closest any two Robots of a group Order are sent to each other, in metres.</summary>
    public const float MinimumGroupSpacing = 1.2f;

    /// <summary>The spacing a group Order uses: <paramref name="requested"/> when positive, else the rules', never under <see cref="MinimumGroupSpacing"/>.</summary>
    public float ResolveGroupSpacing(float requested) =>
        SimMath.Max(requested > 0f ? requested : Definitions.Rules.GroupDestinationSpacing, MinimumGroupSpacing);

    /// <summary>
    /// A navmesh point within <paramref name="reach"/> of the edge of a footprint centred on
    /// <paramref name="center"/>, tried around it starting on Robot <paramref name="robot"/>'s side.
    /// </summary>
    public bool TryFindInteractionPoint(EntityId robot, Vector3 center, Vector2 footprint, float reach, out Vector3 point, out Vector3[]? path)
    {
        point = center;
        path = null;
        return _robotsById.TryGetValue(robot, out RobotState? state)
            && TryFindInteractionPoint(state, center, footprint, reach, out point, out path);
    }

    /// <summary>
    /// Validates sending Robot <paramref name="robot"/> to <paramref name="target"/>: the navmesh
    /// point there and the path to it, without moving it.
    /// </summary>
    public bool TryValidateDestination(EntityId robot, Vector3 target, out Vector3 sampled, out Vector3[]? path, float maxSampleDistance = -1f)
    {
        sampled = target;
        path = null;
        return _robotsById.TryGetValue(robot, out RobotState? state)
            && state.Mover.TryValidateDestination(this, target, out sampled, out path, maxSampleDistance);
    }

    /// <summary>A standoff within <paramref name="weaponRange"/> of Robot or building <paramref name="target"/> that Robot <paramref name="robot"/> can reach.</summary>
    public bool TryFindAttackPoint(EntityId robot, EntityId target, float weaponRange, out Vector3 point, out Vector3[]? path)
    {
        point = Vector3.Zero;
        path = null;
        return _robotsById.TryGetValue(robot, out RobotState? state)
            && TryGetTarget(target, out TargetShape shape)
            && TryFindAttackPoint(state, shape, weaponRange, out point, out path);
    }

    /// <summary>The horizontal distance from <paramref name="point"/> to the edge of Robot or building <paramref name="target"/>; infinite when it is gone.</summary>
    public float DistanceToTargetEdge(EntityId target, Vector3 point)
    {
        return TryGetTarget(target, out TargetShape shape) ? shape.DistanceToEdge(point) : float.PositiveInfinity;
    }

    /// <summary>The offsets around a group move's point that its Robots are offered, nearest first.</summary>
    public static List<Vector3> GroupCandidateOffsets(int robotCount, float spacing)
    {
        List<Vector3> offsets = new(SimMath.Max(robotCount * 3, 24));
        if (robotCount <= 4)
        {
            float r = spacing * 0.65f;
            for (int i = 0; i < robotCount; i++)
            {
                float angle = (float)(SimMath.Pi * 2.0) * i / robotCount + (float)(SimMath.Pi * 0.25);
                offsets.Add(new Vector3((float)SimMath.Cos(angle) * r, 0f, (float)SimMath.Sin(angle) * r));
            }
        }
        else
        {
            offsets.Add(Vector3.Zero);
        }

        for (int ring = 1; ring <= MaxCandidateRings; ring++)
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
    /// The first offset slot around <paramref name="anchor"/> that Robot <paramref name="robot"/> can
    /// reach and that keeps clear of every claimed one; else the anchor itself when reachable.
    /// </summary>
    public bool TryFindDistinctReachableSlot(
        EntityId robot,
        Vector3 anchor,
        IReadOnlyList<Vector3> offsets,
        IReadOnlyList<Vector3> claimed,
        out Vector3 destination,
        out Vector3[]? path)
    {
        destination = anchor;
        path = null;
        if (!_robotsById.TryGetValue(robot, out RobotState? state))
        {
            return false;
        }

        float sampleRadius = state.Mover.SampleRadius;
        float minSeparationSquared = MinDistinctSeparation * MinDistinctSeparation;
        foreach (Vector3 offset in offsets)
        {
            if (state.Mover.TryValidateDestination(this, anchor + offset, out Vector3 sampled, out Vector3[]? found, sampleRadius)
                && IsDistinctFromAll(sampled, claimed, minSeparationSquared))
            {
                destination = sampled;
                path = found;
                return true;
            }
        }

        if (state.Mover.TryValidateDestination(this, anchor, out Vector3 fallback, out Vector3[]? fallbackPath, sampleRadius))
        {
            destination = fallback;
            path = fallbackPath;
            return true;
        }

        return false;
    }

    private bool TryFindInteractionPoint(RobotState robot, Vector3 center, Vector2 footprint, float reach, out Vector3 point, out Vector3[]? path)
    {
        point = center;
        path = null;
        if (!robot.Mover.NavigationEnabled)
        {
            return false;
        }

        float halfX = footprint.X * 0.5f;
        float halfZ = footprint.Y * 0.5f;
        float sampleRadius = SimMath.Max(1.2f, robot.Mover.SampleRadius * 0.65f);
        float preferredAngle = PreferredAngle(robot.Position, center);
        float[] standoffs = [0.65f, 1.0f];
        foreach (float preferred in standoffs)
        {
            float standoff = SimMath.Min(preferred, reach - 0.1f);
            for (int i = 0; i < AngleSteps; i++)
            {
                Vector3 direction = Direction(preferredAngle, i);
                Vector3 edge = ProjectRayToBoxEdge(center, halfX, halfZ, direction);
                Vector3 candidate = new(edge.X + direction.X * standoff, edge.Y, edge.Z + direction.Z * standoff);
                if (!robot.Mover.TryValidateDestination(this, candidate, out Vector3 sampled, out Vector3[]? found, sampleRadius))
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

    private bool TryFindAttackPoint(RobotState robot, TargetShape target, float weaponRange, out Vector3 point, out Vector3[]? path)
    {
        point = Vector3.Zero;
        path = null;
        if (!robot.Mover.NavigationEnabled)
        {
            return false;
        }

        Vector3 center = target.Center;
        float preferredAngle = PreferredAngle(robot.Position, center);
        float sampleRadius = SimMath.Max(1.5f, robot.Mover.SampleRadius * 0.75f);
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

        foreach (float standoff in standoffs)
        {
            for (int i = 0; i < AngleSteps; i++)
            {
                Vector3 direction = Direction(preferredAngle, i);
                Vector3 edge = target.IsBox
                    ? ProjectRayToBoxEdge(center, target.Footprint.X * 0.5f, target.Footprint.Y * 0.5f, direction)
                    : new Vector3(center.X + direction.X * target.Radius, center.Y, center.Z + direction.Z * target.Radius);
                Vector3 candidate = new(edge.X + direction.X * standoff, edge.Y, edge.Z + direction.Z * standoff);
                if (!robot.Mover.TryValidateDestination(this, candidate, out Vector3 sampled, out Vector3[]? found, sampleRadius))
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

    /// <summary>A live Robot or building by id, as a shape to reach or hit.</summary>
    private bool TryGetTarget(EntityId id, out TargetShape shape)
    {
        if (_robotsById.TryGetValue(id, out RobotState? robot) && robot.IsAlive)
        {
            shape = new TargetShape(robot.Side, robot.Position, false, Vector2.Zero, robot.CollisionRadius);
            return true;
        }

        if (_buildingsById.TryGetValue(id, out BuildingState? building) && building.IsAlive)
        {
            shape = new TargetShape(building.Side, building.Position, true, building.Footprint, 0f);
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
    private static Vector3 Direction(float preferredAngle, int step)
    {
        int stepIndex = step == 0 ? 0 : (step % 2 == 1 ? (step + 1) / 2 : -(step / 2));
        float angle = preferredAngle + stepIndex * ((float)(SimMath.Pi * 2.0) / AngleSteps);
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

    /// <summary>A target's footprint: a box for a building, a circle for a Robot.</summary>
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
