using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Systems.Goods;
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

    public static bool TryValidateStationOrder(
        Robot? owner,
        Building? station,
        int cargoAmount,
        RawResourceType cargoType,
        bool requireCargo,
        out RawResourceType stationResourceType,
        out bool alreadyInReach,
        out Vector3 stationPoint,
        out Vector3[]? stationPath,
        out string failureReason)
    {
        stationResourceType = RawResourceType.Wood;
        alreadyInReach = false;
        stationPoint = Vector3.Zero;
        stationPath = null;
        failureReason = string.Empty;

        if (owner == null || !owner.IsAlive || owner.Type != RobotType.Worker)
        {
            failureReason = requireCargo ? "Only Workers can deliver cargo" : "Only Workers can be assigned";
            return false;
        }

        if (station == null || !GodotObject.IsInstanceValid(station) || !station.IsAlive)
        {
            failureReason = "Invalid Resource Station";
            return false;
        }

        if (station.Side != owner.Side)
        {
            failureReason = requireCargo ? "Cannot deliver to enemy building" : "Cannot assign to enemy building";
            return false;
        }

        if (!station.TryGetStationResourceType(out stationResourceType))
        {
            failureReason = "Not a Resource Station";
            return false;
        }

        if (station.IsUnderConstruction)
        {
            failureReason = "Station under construction";
            return false;
        }

        if (requireCargo)
        {
            if (cargoAmount <= 0)
            {
                failureReason = $"No {stationResourceType} cargo to deliver";
                return false;
            }

            if (cargoType != stationResourceType)
            {
                failureReason = $"Cargo does not match {station.DisplayName}";
                return false;
            }
        }
        if (owner.Mover == null)
        {
            failureReason = "Robot cannot move";
            return false;
        }

        if (!TryFindStationApproach(owner, owner.Mover, station, out alreadyInReach, out stationPoint, out stationPath))
        {
            failureReason = "Station unreachable";
            return false;
        }

        return true;
    }

    public static bool TryFindClosestCargoStation(
        Robot owner,
        MoveToTarget mover,
        RawResourceType cargoType,
        out Building? station,
        out bool alreadyInReach,
        out Vector3 stationPoint,
        out Vector3[]? stationPath)
    {
        station = null;
        alreadyInReach = false;
        stationPoint = Vector3.Zero;
        stationPath = null;

        var match = MatchController.FindFor(owner);
        if (match == null)
        {
            return false;
        }

        Vector3 robotPos = GetRobotWorldPosition(owner);
        float closestDistance = float.PositiveInfinity;
        foreach (Building candidate in match.GetBuildings(owner.Side))
        {
            if (!GodotObject.IsInstanceValid(candidate) || !candidate.IsOperational
                || !candidate.TryGetStationResourceType(out RawResourceType resourceType) || resourceType != cargoType)
            {
                continue;
            }

            float distance = candidate.GetHorizontalDistanceToEdge(robotPos);
            if (distance >= closestDistance || !TryFindStationApproach(
                owner, mover, candidate, out bool inReach, out Vector3 point, out Vector3[]? path))
            {
                continue;
            }

            closestDistance = distance;
            station = candidate;
            alreadyInReach = inReach;
            stationPoint = point;
            stationPath = path;
        }

        return station != null;
    }

    private static bool TryFindStationApproach(
        Robot owner,
        MoveToTarget mover,
        Building station,
        out bool alreadyInReach,
        out Vector3 stationPoint,
        out Vector3[]? stationPath)
    {
        float reach = GetInteractionReach(MatchController.FindFor(owner));
        stationPoint = GetRobotWorldPosition(owner);
        stationPath = null;
        alreadyInReach = IsWithinReach(owner, station.GetClosestEdgePoint(stationPoint), reach);
        return alreadyInReach
            || RobotCommandService.TryFindInteractionPoint(mover, station, reach, out stationPoint, out stationPath);
    }

    public static bool TryValidateConstructionOrder(
        Robot? owner,
        Building? site,
        out bool alreadyInReach,
        out Vector3 sitePoint,
        out Vector3[]? sitePath,
        out string failureReason)
    {
        alreadyInReach = false;
        sitePoint = Vector3.Zero;
        sitePath = null;
        failureReason = string.Empty;

        if (owner == null || !owner.IsAlive || owner.Type != RobotType.Worker)
        {
            failureReason = "Only Workers can build";
            return false;
        }

        if (site == null || !GodotObject.IsInstanceValid(site) || !site.IsAlive)
        {
            failureReason = "Invalid Construction site";
            return false;
        }

        if (site.Side != owner.Side)
        {
            failureReason = "Cannot build enemy building";
            return false;
        }

        if (!site.IsUnderConstruction)
        {
            failureReason = "Building already complete";
            return false;
        }

        MoveToTarget? mover = owner.Mover;
        if (mover == null)
        {
            failureReason = "Robot cannot move";
            return false;
        }

        float reach = GetInteractionReach();
        Vector3 robotPos = GetRobotWorldPosition(owner);
        sitePoint = robotPos;
        alreadyInReach = IsWithinReach(owner, site.GetClosestEdgePoint(robotPos), reach);
        if (!alreadyInReach
            && !RobotCommandService.TryFindInteractionPoint(mover, site, reach, out sitePoint, out sitePath))
        {
            failureReason = "Construction site unreachable";
            return false;
        }

        return true;
    }

    public static bool TryValidateAttackOrder(
        Robot? owner,
        SideEntity? target,
        MatchController? controller,
        out bool inRange,
        out Vector3 attackPoint,
        out Vector3[]? attackPath,
        out string failureReason)
    {
        inRange = false;
        attackPoint = Vector3.Zero;
        attackPath = null;
        failureReason = string.Empty;

        if (owner == null || !owner.IsAlive || owner.Type != RobotType.Worker)
        {
            failureReason = "Only Workers can perform melee attacks";
            return false;
        }

        if (controller != null && controller.HasMatchEnded)
        {
            failureReason = "Match has ended";
            return false;
        }

        if (target == null || !GodotObject.IsInstanceValid(target) || !target.IsAlive || !target.IsInsideTree())
        {
            failureReason = "Invalid target";
            return false;
        }

        if (MatchController.AreAllied(controller, target.Side, owner.Side))
        {
            failureReason = "Cannot attack friendly entity";
            return false;
        }

        if (target is not Robot && target is not Building)
        {
            failureReason = "Invalid target";
            return false;
        }

        if (controller != null && controller.FogOfWar != null && controller.FogOfWar.IsInitialized
            && !controller.FogOfWar.CanSideTargetEntity(owner.Side, target))
        {
            failureReason = "Target not visible";
            return false;
        }

        MoveToTarget? mover = owner.Mover;
        if (mover == null)
        {
            failureReason = "Robot cannot move";
            return false;
        }

        Vector3 robotPos = GetRobotWorldPosition(owner);
        attackPoint = robotPos;
        float meleeRange = GetMeleeRange(controller);
        inRange = target.GetHorizontalDistanceToEdge(robotPos) <= meleeRange + 0.15f;
        if (!inRange && !RobotCommandService.TryFindAttackPoint(mover, target, meleeRange, out attackPoint, out attackPath))
        {
            failureReason = "Target unreachable";
            return false;
        }

        return true;
    }

    public static bool TryFindReachableDeposit(
        Robot? owner,
        Building? station,
        RawResourceType resourceType,
        out Deposit? chosenDeposit,
        out Vector3 chosenPoint,
        out Vector3[]? chosenPath)
    {
        chosenDeposit = null;
        chosenPoint = Vector3.Zero;
        chosenPath = null;

        var match = MatchController.FindFor(owner);
        if (match == null || match.Deposits == null || station == null || owner == null || owner.Mover == null)
        {
            return false;
        }

        float maxRange = GetDepositRange(match);
        float maxRangeSqr = maxRange * maxRange;
        Vector3 stationPos = station.IsInsideTree() ? station.GlobalPosition : station.Position;
        Vector3 robotPos = GetRobotWorldPosition(owner);

        List<Deposit> candidates = new();
        IReadOnlyList<Deposit> allDeposits = match.Deposits;
        for (int i = 0; i < allDeposits.Count; i++)
        {
            Deposit d = allDeposits[i];
            if (d == null || !GodotObject.IsInstanceValid(d) || d.IsDepleted || !d.Visible || d.ResourceType != resourceType)
            {
                continue;
            }

            Vector3 depPos = d.IsInsideTree() ? d.GlobalPosition : d.Position;
            Vector3 delta = depPos - stationPos;
            delta.Y = 0f;
            if (delta.LengthSquared() <= maxRangeSqr)
            {
                candidates.Add(d);
            }
        }

        if (candidates.Count == 0)
        {
            return false;
        }

        candidates.Sort((a, b) =>
        {
            Vector3 posA = a.IsInsideTree() ? a.GlobalPosition : a.Position;
            Vector3 posB = b.IsInsideTree() ? b.GlobalPosition : b.Position;
            float da = (posA - robotPos).LengthSquared();
            float db = (posB - robotPos).LengthSquared();
            return da.CompareTo(db);
        });

        float reach = GetInteractionReach(match);
        for (int i = 0; i < candidates.Count; i++)
        {
            if (RobotCommandService.TryFindInteractionPoint(owner.Mover, candidates[i], reach, out Vector3 point, out Vector3[]? path))
            {
                chosenDeposit = candidates[i];
                chosenPoint = point;
                chosenPath = path;
                return true;
            }
        }

        return false;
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

    public static bool TickConstructionMoveStep(
        Robot? owner,
        Building? site,
        ref WorkerState state,
        ref float repathCooldown)
    {
        if (site == null || !GodotObject.IsInstanceValid(site) || !site.IsAlive || !site.IsUnderConstruction)
        {
            return false;
        }

        if (owner == null || owner.Mover == null)
        {
            return true;
        }

        float reach = GetInteractionReach();
        if (IsWithinReach(owner, site.GetClosestEdgePoint(GetRobotWorldPosition(owner)), reach))
        {
            owner.Mover.Stop();
            state = WorkerState.Building;
            return true;
        }

        if (!owner.Mover.IsMoving && repathCooldown <= 0f)
        {
            repathCooldown = 0.35f;
            if (RobotCommandService.TryFindInteractionPoint(owner.Mover, site, reach, out Vector3 point, out Vector3[]? path))
            {
                owner.Mover.TryMoveToValidated(point, path, 0.25f);
            }
            else
            {
                return false;
            }
        }

        return true;
    }

    public static bool TickAttackStep(
        Robot? owner,
        SideEntity? attackTarget,
        MatchController? controller,
        ref float meleeCooldown,
        ref float repathCooldown)
    {
        if (attackTarget == null || !GodotObject.IsInstanceValid(attackTarget) || !attackTarget.IsAlive || !attackTarget.IsInsideTree())
        {
            return false;
        }

        if (owner == null)
        {
            return true;
        }

        if (controller != null && controller.FogOfWar != null && controller.FogOfWar.IsInitialized
            && !controller.FogOfWar.CanSideTargetEntity(owner.Side, attackTarget))
        {
            return false;
        }

        Vector3 robotPos = GetRobotWorldPosition(owner);
        float meleeRange = GetMeleeRange(controller);
        if (attackTarget.GetHorizontalDistanceToEdge(robotPos) <= meleeRange + 0.15f)
        {
            if (owner.Mover != null && owner.Mover.IsMoving)
            {
                owner.Mover.Stop();
            }

            Vector3 targetPos = attackTarget.IsInsideTree() ? attackTarget.GlobalPosition : attackTarget.Position;
            FaceTarget(owner, targetPos);
            if (meleeCooldown <= 0f)
            {
                meleeCooldown = GetMeleeInterval(controller);
                attackTarget.TakeDamage(GetMeleeDamage(controller));
                if (!GodotObject.IsInstanceValid(attackTarget) || !attackTarget.IsAlive)
                {
                    return false;
                }
            }
            return true;
        }

        if (owner.Mover != null && (!owner.Mover.IsMoving || repathCooldown <= 0f))
        {
            repathCooldown = 0.35f;
            if (RobotCommandService.TryFindAttackPoint(owner.Mover, attackTarget, meleeRange, out Vector3 point, out Vector3[]? path))
            {
                owner.Mover.TryMoveToValidated(point, path, 0.2f);
            }
            else
            {
                return false;
            }
        }

        return true;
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
