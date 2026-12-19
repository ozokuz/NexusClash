using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;

namespace NexusClash.Systems.Orders;

/// <summary>NavMesh point sampling for attack standoffs, building/deposit interaction edges, and group destination slots.</summary>
internal static class OrderNavigationPoints
{
    private const float MinDistinctSeparation = 0.85f;
    private const int MaxCandidateRings = 5;

    public static bool TryFindAttackPoint(
        MoveToTarget? mover,
        SideEntity? target,
        float weaponRange,
        out Vector3 sampledPoint,
        out Vector3[]? validPath)
    {
        sampledPoint = Vector3.Zero;
        validPath = null;

        if (mover == null || mover.Body == null || target == null || !GodotObject.IsInstanceValid(target) || !target.IsAlive)
        {
            return false;
        }

        Vector3 center = target.IsInsideTree() ? target.GlobalPosition : target.Position;
        Vector3 moverPos = mover.Body.IsInsideTree() ? mover.Body.GlobalPosition : mover.Body.Position;
        Vector3 fromCenter = moverPos - center;
        fromCenter.Y = 0f;
        float preferredAngle = fromCenter.LengthSquared() > 0.01f
            ? Mathf.Atan2(fromCenter.Z, fromCenter.X)
            : 0f;

        float sampleRadius = Mathf.Max(1.5f, mover.GetSampleRadius() * 0.75f);
        float[] standoffs;
        if (weaponRange <= 2f)
        {
            standoffs = new[]
            {
                Mathf.Max(0.55f, weaponRange - 0.55f),
                Mathf.Max(0.65f, weaponRange - 0.25f),
                Mathf.Max(0.65f, weaponRange - 0.1f)
            };
        }
        else
        {
            float maxStandoff = Mathf.Max(0.8f, weaponRange - 0.55f);
            float midStandoff = Mathf.Max(0.8f, weaponRange * 0.55f);
            float closeStandoff = Mathf.Min(1.25f, maxStandoff);
            standoffs = new[] { maxStandoff, midStandoff, closeStandoff };
        }

        const int angleSteps = 12;
        var targetBuilding = target as Building;
        var targetRobot = target as Robot;

        for (int s = 0; s < standoffs.Length; s++)
        {
            float standoff = standoffs[s];
            for (int i = 0; i < angleSteps; i++)
            {
                int stepIndex = i == 0 ? 0 : ((i % 2 == 1) ? (i + 1) / 2 : -(i / 2));
                float angle = preferredAngle + stepIndex * (Mathf.Pi * 2f / angleSteps);
                Vector3 dir = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

                Vector3 edgePoint;
                if (targetBuilding != null)
                {
                    edgePoint = ProjectRayToBoxEdge(center, targetBuilding.FootprintSize.X * 0.5f, targetBuilding.FootprintSize.Y * 0.5f, dir);
                }
                else if (targetRobot != null)
                {
                    edgePoint = center + dir * targetRobot.CollisionRadius;
                }
                else
                {
                    edgePoint = center;
                }

                Vector3 candidate = edgePoint + dir * standoff;
                if (!mover.TryValidateDestination(candidate, out Vector3 sampled, out Vector3[]? path, sampleRadius))
                {
                    continue;
                }

                if (target.GetHorizontalDistanceToEdge(sampled) <= weaponRange + 0.05f)
                {
                    sampledPoint = sampled;
                    validPath = path;
                    return true;
                }
            }
        }

        return false;
    }

    public static bool TryFindInteractionPoint(
        MoveToTarget? mover,
        Building? target,
        float interactionReach,
        out Vector3 sampledPoint,
        out Vector3[]? validPath)
    {
        sampledPoint = Vector3.Zero;
        validPath = null;

        if (mover == null || target == null || !GodotObject.IsInstanceValid(target))
        {
            return false;
        }

        Vector3 center = target.IsInsideTree() ? target.GlobalPosition : target.Position;
        return TryFindInteractionPointAroundBox(
            mover,
            center,
            target.FootprintSize,
            interactionReach,
            out sampledPoint,
            out validPath);
    }

    public static bool TryFindInteractionPoint(
        MoveToTarget? mover,
        Deposit? target,
        float interactionReach,
        out Vector3 sampledPoint,
        out Vector3[]? validPath)
    {
        sampledPoint = Vector3.Zero;
        validPath = null;

        if (mover == null || target == null || !GodotObject.IsInstanceValid(target))
        {
            return false;
        }

        Vector3 center = target.IsInsideTree() ? target.GlobalPosition : target.Position;
        return TryFindInteractionPointAroundBox(
            mover,
            center,
            target.FootprintSize,
            interactionReach,
            out sampledPoint,
            out validPath);
    }

    public static bool TryFindDistinctReachableSlot(
        MoveToTarget mover,
        Vector3 anchor,
        List<Vector3> candidateOffsets,
        List<Vector3> claimedDestinations,
        out Vector3 chosenDestination,
        out Vector3[]? chosenPath)
    {
        chosenDestination = anchor;
        chosenPath = null;

        float sampleRadius = mover.GetSampleRadius();
        float minSepSqr = MinDistinctSeparation * MinDistinctSeparation;

        for (int c = 0; c < candidateOffsets.Count; c++)
        {
            Vector3 candidate = anchor + candidateOffsets[c];
            if (!mover.TryValidateDestination(candidate, out Vector3 sampled, out Vector3[]? path, sampleRadius))
            {
                continue;
            }

            if (IsDistinctFromAll(sampled, claimedDestinations, minSepSqr))
            {
                chosenDestination = sampled;
                chosenPath = path;
                return true;
            }
        }

        if (mover.TryValidateDestination(anchor, out Vector3 fallbackSampled, out Vector3[]? fallbackPath, sampleRadius))
        {
            chosenDestination = fallbackSampled;
            chosenPath = fallbackPath;
            return true;
        }

        return false;
    }

    public static List<Vector3> BuildGroupCandidateOffsets(int robotCount, float spacing)
    {
        List<Vector3> offsets = new(Mathf.Max(robotCount * 3, 24));

        if (robotCount <= 4)
        {
            float r = spacing * 0.65f;
            for (int i = 0; i < robotCount; i++)
            {
                float angle = (Mathf.Pi * 2f * i / robotCount) + (Mathf.Pi * 0.25f);
                offsets.Add(new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r));
            }
        }
        else
        {
            offsets.Add(Vector3.Zero);
        }

        for (int ring = 1; ring <= MaxCandidateRings; ring++)
        {
            float radius = ring * spacing;
            int slotsInRing = Mathf.Max(6, ring * 6);
            for (int s = 0; s < slotsInRing; s++)
            {
                float angle = (Mathf.Pi * 2f * s / slotsInRing) + (ring * 0.35f);
                offsets.Add(new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
            }
        }

        return offsets;
    }

    private static bool TryFindInteractionPointAroundBox(
        MoveToTarget mover,
        Vector3 center,
        Vector2 footprintSize,
        float interactionReach,
        out Vector3 sampledPoint,
        out Vector3[]? validPath)
    {
        sampledPoint = center;
        validPath = null;

        if (mover.Body == null)
        {
            return false;
        }

        float halfX = footprintSize.X * 0.5f;
        float halfZ = footprintSize.Y * 0.5f;
        float sampleRadius = Mathf.Max(1.2f, mover.GetSampleRadius() * 0.65f);

        Vector3 moverPos = mover.Body.IsInsideTree() ? mover.Body.GlobalPosition : mover.Body.Position;
        Vector3 fromCenter = moverPos - center;
        fromCenter.Y = 0f;
        float preferredAngle = fromCenter.LengthSquared() > 0.01f
            ? Mathf.Atan2(fromCenter.Z, fromCenter.X)
            : 0f;

        float[] standoffs = { 0.65f, 1.0f };
        const int angleSteps = 12;

        for (int s = 0; s < standoffs.Length; s++)
        {
            float standoff = Mathf.Min(standoffs[s], interactionReach - 0.1f);
            for (int i = 0; i < angleSteps; i++)
            {
                int stepIndex = i == 0 ? 0 : ((i % 2 == 1) ? (i + 1) / 2 : -(i / 2));
                float angle = preferredAngle + stepIndex * (Mathf.Pi * 2f / angleSteps);

                Vector3 dir = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 edgePoint = ProjectRayToBoxEdge(center, halfX, halfZ, dir);
                Vector3 candidate = edgePoint + dir * standoff;

                if (!mover.TryValidateDestination(candidate, out Vector3 sampled, out Vector3[]? path, sampleRadius))
                {
                    continue;
                }

                Vector3 closestEdge = ClampToBoxEdge(sampled, center, halfX, halfZ);
                Vector3 delta = sampled - closestEdge;
                delta.Y = 0f;
                if (delta.LengthSquared() <= (interactionReach + 0.1f) * (interactionReach + 0.1f))
                {
                    sampledPoint = sampled;
                    validPath = path;
                    return true;
                }
            }
        }

        return false;
    }

    private static Vector3 ProjectRayToBoxEdge(Vector3 center, float halfX, float halfZ, Vector3 dir)
    {
        float absX = Mathf.Abs(dir.X);
        float absZ = Mathf.Abs(dir.Z);
        float tx = absX > 0.0001f ? halfX / absX : float.MaxValue;
        float tz = absZ > 0.0001f ? halfZ / absZ : float.MaxValue;
        float t = Mathf.Min(tx, tz);
        return new Vector3(center.X + dir.X * t, center.Y, center.Z + dir.Z * t);
    }

    private static Vector3 ClampToBoxEdge(Vector3 point, Vector3 center, float halfX, float halfZ)
    {
        return new Vector3(
            Mathf.Clamp(point.X, center.X - halfX, center.X + halfX),
            center.Y,
            Mathf.Clamp(point.Z, center.Z - halfZ, center.Z + halfZ));
    }

    private static bool IsDistinctFromAll(Vector3 candidate, List<Vector3> claimed, float minSepSqr)
    {
        for (int i = 0; i < claimed.Count; i++)
        {
            Vector3 delta = candidate - claimed[i];
            delta.Y = 0f;
            if (delta.LengthSquared() < minSepSqr)
            {
                return false;
            }
        }

        return true;
    }
}
