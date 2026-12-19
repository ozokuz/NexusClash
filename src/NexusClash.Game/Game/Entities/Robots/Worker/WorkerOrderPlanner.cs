using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Robots;
using NexusClash.Systems.Orders;

namespace NexusClash.Entities.Robots.Worker;

/// <summary>Order validation, reachable Deposit search, and resource-backed tuning helpers for Workers.</summary>
internal static class WorkerOrderPlanner
{
    public static float GetInteractionReach(MatchController? controller = null)
    {
        MatchConfig? config = controller?.Config ?? MatchController.FindFor(null)?.Config;
        return config != null && config.WorkerInteractionReach > 0f
            ? config.WorkerInteractionReach
            : MatchConfigSnapshot.GetDefault().WorkerInteractionReach;
    }

    public static int GetCarryCapacity(MatchController? controller = null)
    {
        MatchConfig? config = controller?.Config ?? MatchController.FindFor(null)?.Config;
        int raw = config != null && config.WorkerCarryCapacity > 0
            ? config.WorkerCarryCapacity
            : MatchConfigSnapshot.GetDefault().WorkerCarryCapacity;
        return Mathf.Max(1, raw);
    }

    public static float GetFillSeconds(MatchController? controller = null)
    {
        MatchConfig? config = controller?.Config ?? MatchController.FindFor(null)?.Config;
        float raw = config != null && config.WorkerFillSeconds > 0f
            ? config.WorkerFillSeconds
            : MatchConfigSnapshot.GetDefault().WorkerFillSeconds;
        return Mathf.Max(0.1f, raw);
    }

    public static float GetUnloadSeconds(MatchController? controller = null)
    {
        MatchConfig? config = controller?.Config ?? MatchController.FindFor(null)?.Config;
        float raw = config != null && config.WorkerUnloadSeconds > 0f
            ? config.WorkerUnloadSeconds
            : MatchConfigSnapshot.GetDefault().WorkerUnloadSeconds;
        return Mathf.Max(0.05f, raw);
    }

    public static float GetDepositRange(MatchController? controller = null)
    {
        MatchConfig? config = controller?.Config ?? MatchController.FindFor(null)?.Config;
        return config != null ? config.ResourceStationDepositRange : MatchConfigSnapshot.GetDefault().ResourceStationDepositRange;
    }

    public static int GetMeleeDamage(MatchController? controller = null)
    {
        MatchConfig? config = controller?.Config ?? MatchController.FindFor(null)?.Config;
        int raw = config != null && config.WorkerMeleeDamage > 0
            ? config.WorkerMeleeDamage
            : MatchConfigSnapshot.GetDefault().WorkerMeleeDamage;
        return Mathf.Max(1, raw);
    }

    public static float GetMeleeInterval(MatchController? controller = null)
    {
        MatchConfig? config = controller?.Config ?? MatchController.FindFor(null)?.Config;
        float raw = config != null && config.WorkerMeleeInterval > 0f
            ? config.WorkerMeleeInterval
            : MatchConfigSnapshot.GetDefault().WorkerMeleeInterval;
        return Mathf.Max(0.05f, raw);
    }

    public static float GetMeleeRange(MatchController? controller = null)
    {
        MatchConfig? config = controller?.Config ?? MatchController.FindFor(null)?.Config;
        float raw = config != null && config.WorkerMeleeRange > 0f
            ? config.WorkerMeleeRange
            : MatchConfigSnapshot.GetDefault().WorkerMeleeRange;
        return Mathf.Max(0.5f, raw);
    }

    public static string FormatActivityLabel(
        WorkerState state,
        Deposit? targetDeposit,
        Building? assignedStation,
        bool oneTimeDelivery,
        RawResourceType cargoType,
        Building? assignedConstructionSite,
        SideEntity? attackTarget,
        Robot? owner)
    {
        return state switch
        {
            WorkerState.MovingToDeposit => targetDeposit != null
                ? $"Moving to {targetDeposit.ResourceType} Deposit"
                : "Moving to Deposit",
            WorkerState.Gathering => targetDeposit != null
                ? $"Gathering {targetDeposit.ResourceType}"
                : "Gathering",
            WorkerState.MovingToStation => oneTimeDelivery
                ? (assignedStation != null
                    ? $"Delivering {cargoType} to {assignedStation.DisplayName}"
                    : "Delivering cargo")
                : (assignedStation != null
                    ? $"Returning to {assignedStation.DisplayName}"
                    : "Returning cargo"),
            WorkerState.Unloading => assignedStation != null
                ? $"Unloading at {assignedStation.DisplayName}"
                : "Unloading",
            WorkerState.MovingToConstructionSite => assignedConstructionSite != null
                ? $"Moving to build {assignedConstructionSite.DisplayName}"
                : "Moving to build",
            WorkerState.Building => assignedConstructionSite != null
                ? $"Building {assignedConstructionSite.DisplayName}"
                : "Building",
            WorkerState.Attacking => attackTarget != null
                ? $"Attacking {attackTarget.DisplayName}"
                : "Attacking",
            _ => owner != null && owner.Mover != null && owner.Mover.IsMoving ? "Moving" : "Idle"
        };
    }

    public static void FaceTarget(Robot owner, Vector3 targetWorldPos)
    {
        Vector3 pos = GetRobotWorldPosition(owner);
        Vector3 dir = targetWorldPos - pos;
        dir.Y = 0f;
        if (dir.LengthSquared() > 0.001f)
        {
            float yaw = Mathf.Atan2(dir.X, dir.Z);
            owner.Rotation = new Vector3(0f, yaw, 0f);
        }
    }

    public static Vector3 GetRobotWorldPosition(Robot owner)
    {
        return owner.IsInsideTree() ? owner.GlobalPosition : owner.Position;
    }

    public static bool IsWithinReach(Robot? owner, Vector3 closestEdgePoint, float reach)
    {
        if (owner == null)
        {
            return false;
        }

        Vector3 pos = GetRobotWorldPosition(owner);
        Vector3 delta = pos - closestEdgePoint;
        delta.Y = 0f;
        return delta.LengthSquared() <= (reach + 0.15f) * (reach + 0.15f);
    }
}
