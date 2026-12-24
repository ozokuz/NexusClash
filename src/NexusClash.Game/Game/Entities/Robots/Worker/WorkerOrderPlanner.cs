using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation;
using NexusClash.Simulation.Robots;
using NexusClash.Systems.Orders;

namespace NexusClash.Entities.Robots.Worker;

/// <summary>Order validation, reachable Deposit search, and resource-backed tuning helpers for Workers.</summary>
internal static class WorkerOrderPlanner
{
    /// <summary>
    /// The Worker tuning of <paramref name="controller"/>'s match config; outside a match, the
    /// authored Worker definition's.
    /// </summary>
    public static float GetInteractionReach(MatchController? controller = null) =>
        ConfigOf(controller)?.WorkerInteractionReach ?? WorkerDefinition.InteractionReach;

    public static int GetCarryCapacity(MatchController? controller = null) =>
        Mathf.Max(1, ConfigOf(controller)?.WorkerCarryCapacity ?? WorkerDefinition.CarryCapacity);

    public static float GetFillSeconds(MatchController? controller = null) =>
        Mathf.Max(0.1f, ConfigOf(controller)?.WorkerFillSeconds ?? WorkerDefinition.FillSeconds);

    public static float GetUnloadSeconds(MatchController? controller = null) =>
        Mathf.Max(0.05f, ConfigOf(controller)?.WorkerUnloadSeconds ?? WorkerDefinition.UnloadSeconds);

    public static int GetMeleeDamage(MatchController? controller = null) =>
        Mathf.Max(1, ConfigOf(controller)?.WorkerMeleeDamage ?? WorkerDefinition.WeaponDamage);

    public static float GetMeleeInterval(MatchController? controller = null) =>
        Mathf.Max(0.05f, ConfigOf(controller)?.WorkerMeleeInterval ?? WorkerDefinition.AttackInterval);

    public static float GetMeleeRange(MatchController? controller = null) =>
        Mathf.Max(0.5f, ConfigOf(controller)?.WorkerMeleeRange ?? WorkerDefinition.AttackRange);

    private static MatchConfig? ConfigOf(MatchController? controller) => (controller ?? MatchController.FindFor(null))?.Config;

    private static RobotDefinition WorkerDefinition => Robot.GetDefinition(RobotType.Worker);

    public static string FormatActivityLabel(
        WorkerState state,
        Deposit? targetDeposit,
        Building? assignedStation,
        bool oneTimeDelivery,
        DefinitionId? cargoType,
        Building? assignedConstructionSite,
        SideEntity? attackTarget,
        Robot? owner)
    {
        return state switch
        {
            WorkerState.MovingToDeposit => targetDeposit != null
                ? $"Moving to {GoodCatalog.GetDisplayName(targetDeposit.Good)} Deposit"
                : "Moving to Deposit",
            WorkerState.Gathering => targetDeposit != null
                ? $"Gathering {GoodCatalog.GetDisplayName(targetDeposit.Good)}"
                : "Gathering",
            WorkerState.MovingToStation => oneTimeDelivery
                ? (assignedStation != null && cargoType is { } cargo
                    ? $"Delivering {GoodCatalog.GetDisplayName(cargo)} to {assignedStation.DisplayName}"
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
