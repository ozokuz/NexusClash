using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;

namespace NexusClash.Entities.Robots.CombatRobot;

/// <summary>
/// Picks what an Attack-moving Combat robot fights: the visible enemy in weapon range with the highest
/// priority (Combat robots, then Turrets, then Workers, then other buildings), nearest first within a priority.
/// </summary>
internal static class AttackMoveTargeting
{
    private const int NoPriority = int.MaxValue;

    public static SideEntity? FindPriorityTargetInRange(Robot owner, MatchController controller, float weaponRange)
    {
        Vector3 myPos = CombatRobotTargeting.GetRobotWorldPosition(owner);
        SideEntity? best = null;
        int bestPriority = NoPriority;
        float bestDistance = float.MaxValue;

        foreach (SideId enemySide in controller.EnemiesOf(owner.Side))
        {
            IReadOnlyList<Robot> robots = controller.GetRobots(enemySide);
            for (int i = 0; i < robots.Count; i++)
            {
                Robot robot = robots[i];
                int priority = robot.Type == RobotType.CombatRobot ? 0 : 2;
                Consider(robot, priority, owner, controller, myPos, weaponRange, ref best, ref bestPriority, ref bestDistance);
            }

            IReadOnlyList<Building> buildings = controller.GetBuildings(enemySide);
            for (int i = 0; i < buildings.Count; i++)
            {
                Building building = buildings[i];
                int priority = building.Type == BuildingType.Turret && !building.IsUnderConstruction ? 1 : 3;
                Consider(building, priority, owner, controller, myPos, weaponRange, ref best, ref bestPriority, ref bestDistance);
            }
        }

        return best;
    }

    private static void Consider(
        SideEntity candidate,
        int priority,
        Robot owner,
        MatchController controller,
        Vector3 myPos,
        float weaponRange,
        ref SideEntity? best,
        ref int bestPriority,
        ref float bestDistance)
    {
        if (priority > bestPriority)
        {
            return;
        }

        if (candidate == null || !GodotObject.IsInstanceValid(candidate) || !candidate.IsAlive || !candidate.IsInsideTree())
        {
            return;
        }

        float distance = candidate.GetHorizontalDistanceToEdge(myPos);
        if (distance > weaponRange + 0.05f || (priority == bestPriority && distance >= bestDistance))
        {
            return;
        }

        if (controller.FogOfWar != null && controller.FogOfWar.IsInitialized
            && !controller.FogOfWar.IsEntityVisibleTo(owner.Side, candidate))
        {
            return;
        }

        best = candidate;
        bestPriority = priority;
        bestDistance = distance;
    }
}
