using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Combat;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;

namespace NexusClash.Entities.Robots.CombatRobot;

/// <summary>Target validation, Munitions Factory lookup, auto-targeting, and shot FX helpers for Combat robots.</summary>
internal static class CombatRobotTargeting
{
    public static bool TryResolveAttackOrderTarget(
        Robot? owner,
        MoveToTarget? activeMover,
        SideEntity? target,
        MatchController? controller,
        float weaponRange,
        out bool inRange,
        out Vector3 attackPoint,
        out Vector3[]? attackPath,
        out string failureReason)
    {
        inRange = false;
        attackPoint = Vector3.Zero;
        attackPath = null;

        if (!ValidateAttackTarget(owner, activeMover, target, controller, out failureReason))
        {
            return false;
        }

        Vector3 myPos = GetRobotWorldPosition(owner!);
        attackPoint = myPos;
        inRange = target!.GetHorizontalDistanceToEdge(myPos) <= weaponRange + 0.05f;
        if (!inRange && !RobotCommandService.TryFindAttackPoint(activeMover, target, weaponRange, out attackPoint, out attackPath))
        {
            failureReason = "Target unreachable";
            return false;
        }

        return true;
    }

    public static bool ValidateAttackTarget(
        Robot? owner,
        MoveToTarget? activeMover,
        SideEntity? target,
        MatchController? controller,
        out string failureReason)
    {
        failureReason = string.Empty;

        if (owner == null || !owner.IsAlive || owner.Type != RobotType.CombatRobot)
        {
            failureReason = "Only Combat robots can attack";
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

        if (activeMover == null)
        {
            failureReason = "Robot cannot move";
            return false;
        }

        return true;
    }

    public static bool TryResolveRearmOrderTarget(
        Robot? owner,
        MoveToTarget? activeMover,
        MatchController? controller,
        Building? targetFactory,
        bool isMagazineFull,
        float reach,
        out Building? chosenFactory,
        out bool alreadyInReach,
        out Vector3 interactionPoint,
        out Vector3[]? interactionPath,
        out string failureReason)
    {
        chosenFactory = null;
        alreadyInReach = false;
        interactionPoint = Vector3.Zero;
        interactionPath = null;
        failureReason = string.Empty;

        if (owner == null || !owner.IsAlive || owner.Type != RobotType.CombatRobot)
        {
            failureReason = "Only Combat robots can rearm";
            return false;
        }

        if (controller != null && controller.HasMatchEnded)
        {
            failureReason = "Match has ended";
            return false;
        }

        if (isMagazineFull)
        {
            failureReason = "Magazine already full";
            return false;
        }

        if (activeMover == null)
        {
            failureReason = "Robot cannot move";
            return false;
        }

        Vector3 myPos = GetRobotWorldPosition(owner);
        interactionPoint = myPos;

        if (targetFactory != null)
        {
            if (!ValidateExplicitRearmFactory(owner, targetFactory, out failureReason))
            {
                return false;
            }

            bool inReach = targetFactory.GetHorizontalDistanceToEdge(myPos) <= reach + 0.15f;
            if (!inReach && !RobotCommandService.TryFindInteractionPoint(activeMover, targetFactory, reach, out interactionPoint, out interactionPath))
            {
                failureReason = "Munitions Factory unreachable";
                return false;
            }

            chosenFactory = targetFactory;
            alreadyInReach = inReach;
            return true;
        }

        if (controller == null || !TryFindNearestReachableMunitionsFactory(
            owner, activeMover, controller, reach, out chosenFactory, out alreadyInReach, out interactionPoint, out interactionPath))
        {
            failureReason = "No reachable Munitions Factory";
            return false;
        }

        return true;
    }

    public static bool ValidateExplicitRearmFactory(Robot owner, Building targetFactory, out string failureReason)
    {
        failureReason = string.Empty;

        if (!GodotObject.IsInstanceValid(targetFactory) || !targetFactory.IsAlive || targetFactory.Type != BuildingType.MunitionsFactory)
        {
            failureReason = "Not a Munitions Factory";
            return false;
        }

        if (targetFactory.Side != owner.Side)
        {
            failureReason = "Cannot rearm at enemy building";
            return false;
        }

        if (targetFactory.IsUnderConstruction)
        {
            failureReason = "Munitions Factory under construction";
            return false;
        }

        return true;
    }

    public static bool TryFindNearestReachableMunitionsFactory(
        Robot owner,
        MoveToTarget? activeMover,
        MatchController? controller,
        float rearmInteractionReach,
        out Building? chosenFactory,
        out bool alreadyInReach,
        out Vector3 interactionPoint,
        out Vector3[]? interactionPath)
    {
        chosenFactory = null;
        alreadyInReach = false;
        interactionPoint = GetRobotWorldPosition(owner);
        interactionPath = null;

        if (controller == null || activeMover == null)
        {
            return false;
        }

        IReadOnlyList<Building> buildings = controller.GetBuildings(owner.Side);
        if (buildings == null || buildings.Count == 0)
        {
            return false;
        }

        List<Building> candidates = new();
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b != null && GodotObject.IsInstanceValid(b) && b.IsOperational && b.Type == BuildingType.MunitionsFactory)
            {
                candidates.Add(b);
            }
        }

        if (candidates.Count == 0)
        {
            return false;
        }

        Vector3 myPos = GetRobotWorldPosition(owner);
        candidates.Sort((a, b) =>
        {
            float da = (GetEntityWorldPosition(a) - myPos).LengthSquared();
            float db = (GetEntityWorldPosition(b) - myPos).LengthSquared();
            return da.CompareTo(db);
        });

        for (int i = 0; i < candidates.Count; i++)
        {
            Building candidate = candidates[i];
            if (candidate.GetHorizontalDistanceToEdge(myPos) <= rearmInteractionReach + 0.15f)
            {
                chosenFactory = candidate;
                alreadyInReach = true;
                return true;
            }

            if (RobotCommandService.TryFindInteractionPoint(activeMover, candidate, rearmInteractionReach, out Vector3 point, out Vector3[]? path))
            {
                chosenFactory = candidate;
                alreadyInReach = false;
                interactionPoint = point;
                interactionPath = path;
                return true;
            }
        }

        return false;
    }

    public static Robot? FindNearestEnemyCombatRobotInRange(Robot owner, MatchController controller, float weaponRange)
    {
        Robot? nearest = null;
        float bestDist = float.MaxValue;
        Vector3 myPos = GetRobotWorldPosition(owner);

        foreach (SideId enemySide in controller.EnemiesOf(owner.Side))
        {
            IReadOnlyList<Robot> enemyRobots = controller.GetRobots(enemySide);
            for (int i = 0; i < enemyRobots.Count; i++)
            {
                Robot candidate = enemyRobots[i];
                if (candidate == null || !GodotObject.IsInstanceValid(candidate) || !candidate.IsAlive || !candidate.IsInsideTree())
                {
                    continue;
                }

                if (candidate.Type != RobotType.CombatRobot)
                {
                    continue;
                }

                float dist = candidate.GetHorizontalDistanceToEdge(myPos);
                if (dist > weaponRange + 0.05f || dist >= bestDist)
                {
                    continue;
                }

                if (controller.FogOfWar != null && controller.FogOfWar.IsInitialized
                    && !controller.FogOfWar.IsEntityVisibleTo(owner.Side, candidate))
                {
                    continue;
                }

                bestDist = dist;
                nearest = candidate;
            }
        }

        return nearest;
    }

    public static string FormatActivityLabel(CombatRobotState state, SideEntity? explicitTarget, MoveToTarget? activeMover)
    {
        return state switch
        {
            CombatRobotState.Attacking => explicitTarget != null && GodotObject.IsInstanceValid(explicitTarget)
                ? $"Attacking {explicitTarget.DisplayName}"
                : "Attacking",
            CombatRobotState.Rearming => "Rearming",
            CombatRobotState.WaitingForAmmo => "Waiting for Ammo",
            CombatRobotState.Moving => "Moving",
            CombatRobotState.AttackMoving => "Attack-moving",
            _ => activeMover != null && activeMover.IsMoving ? "Moving" : "Idle"
        };
    }

    public static int SpendReloadAmmo(Robot owner, MatchController? controller, int magazineCapacity, int currentAmmo)
    {
        int needed = Mathf.Max(0, magazineCapacity - currentAmmo);
        if (controller == null || needed <= 0)
        {
            return 0;
        }

        GoodsContext at = GoodsContexts.At(owner);
        int take = Mathf.Min(needed, controller.Goods.Available(owner.Side, at).Ammo);
        return take > 0 && controller.Goods.TryCharge(owner.Side, at, new GoodAmounts(0, 0, 0, 0, take)) ? take : 0;
    }

    public static void ApplyShotEffects(Robot owner, SideEntity target, int damagePerShot, MatchController? match = null)
    {
        Vector3 muzzlePos = GetRobotWorldPosition(owner) + Vector3.Up * 1.24f;
        Vector3 targetPos = GetEntityWorldPosition(target) + Vector3.Up * 0.9f;
        MatchController? controller = match ?? MatchController.FindFor(owner);
        CombatShotResolver.ResolveShot(controller, owner, target, muzzlePos, targetPos, damagePerShot);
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

    public static Vector3 GetEntityWorldPosition(SideEntity entity)
    {
        return entity.IsInsideTree() ? entity.GlobalPosition : entity.Position;
    }
}
