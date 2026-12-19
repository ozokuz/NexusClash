using System.Collections.Generic;
using System.Text;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Bot;
using NexusClash.World;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Tests.Systems.Bot;

/// <summary>
/// Deterministic simulation stepping, entity spawning, and diagnostic helpers for Bot tests.
/// </summary>
internal static class BotTestHarness
{
    public static void StepSimulation(MatchController match, MatchBot? bot, MatchBot? playerBot, float dt)
    {
        if (match.HasMatchEnded)
        {
            return;
        }

        StepSimulation(match, new[] { bot, playerBot }, dt);
    }

    /// <summary>Steps every Side's Buildings and Robots, refreshes the fog, then ticks each of <paramref name="bots"/>.</summary>
    public static void StepSimulation(MatchController match, IEnumerable<MatchBot?> bots, float dt)
    {
        if (match.HasMatchEnded)
        {
            return;
        }

        foreach (SideId side in match.Sides)
        {
            StepSideEntities(match, side, dt);
        }

        match.FogOfWar?.RefreshVisibility();

        foreach (MatchBot? bot in bots)
        {
            bot?.TickBot(dt, match);
        }
    }

    /// <summary>Has <paramref name="bot"/> decide once now over <paramref name="dt"/> seconds, its orders going through the match.</summary>
    public static void TickBot(this MatchBot bot, float dt, MatchController match) => bot.Decide(match.Simulation!, match.BotOrders, dt);

    public static Building CreateOperationalBuilding(
        Node parent,
        string name,
        SideId side,
        BuildingType type,
        Vector3 pos,
        MatchConfig config,
        MatchController match)
    {
        Building b = ArenaBuilder.CreateBuildingNode(name, pos, side, type, config, parent, startUnderConstruction: false);
        match.RegisterBuilding(b);
        return b;
    }

    public static Robot SpawnLoadedCombatRobot(MatchController match, SideId side, Vector3 pos)
    {
        Robot robot = match.SpawnRobot(side, RobotType.CombatRobot, pos);
        robot.Combat!.SetAmmoForTesting(robot.MagazineCapacity);
        return robot;
    }

    public static int CountBuildings(SideState side, BuildingType type)
    {
        int count = 0;
        for (int i = 0; i < side.Buildings.Count; i++)
        {
            Building b = side.Buildings[i];
            if (b != null && GodotObject.IsInstanceValid(b) && b.IsAlive && b.Type == type)
            {
                count++;
            }
        }
        return count;
    }

    public static Building? FindFirstBuilding(SideState side, BuildingType type)
    {
        for (int i = 0; i < side.Buildings.Count; i++)
        {
            Building b = side.Buildings[i];
            if (b != null && GodotObject.IsInstanceValid(b) && b.IsAlive && b.Type == type)
            {
                return b;
            }
        }
        return null;
    }

    public static int CountLiveRobots(SideState side, RobotType type)
    {
        int count = 0;
        for (int i = 0; i < side.Robots.Count; i++)
        {
            Robot r = side.Robots[i];
            if (r != null && GodotObject.IsInstanceValid(r) && r.IsAlive && r.Type == type)
            {
                count++;
            }
        }
        return count;
    }

    public static string DescribeWorkers(SideState side)
    {
        StringBuilder sb = new();
        for (int i = 0; i < side.Robots.Count; i++)
        {
            Robot r = side.Robots[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive || r.Type != RobotType.Worker || r.Worker == null)
            {
                continue;
            }

            if (sb.Length > 0)
            {
                sb.Append(", ");
            }

            string st = r.Worker.AssignedStation != null ? r.Worker.AssignedStation.Type.ToString() : "None";
            sb.Append($"{r.Worker.State}({st},cargo={r.Worker.CargoAmount})");
        }
        return sb.ToString();
    }

    public static string DescribeBuildings(SideState side)
    {
        StringBuilder sb = new();
        for (int i = 0; i < side.Buildings.Count; i++)
        {
            Building b = side.Buildings[i];
            if (b == null || !GodotObject.IsInstanceValid(b))
            {
                continue;
            }

            if (sb.Length > 0)
            {
                sb.Append(", ");
            }

            sb.Append($"{b.Type}(op={b.IsOperational},uc={b.IsUnderConstruction})");
        }
        return sb.ToString();
    }

    public static string FormatTime(float seconds)
    {
        if (seconds < 0f)
        {
            return "n/a";
        }

        int mins = Mathf.FloorToInt(seconds / 60f);
        float secs = seconds - mins * 60f;
        return $"{mins}m {secs:00.0}s ({seconds:0.0}s)";
    }

    private static void StepSideEntities(MatchController match, SideId side, float dt)
    {
        // Snapshot lists because production/combat can spawn or destroy entities mid-step.
        List<Building> buildings = new(match.GetBuildings(side));
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b == null || !GodotObject.IsInstanceValid(b) || !b.IsAlive)
            {
                continue;
            }

            if (b.IsUnderConstruction)
            {
                b.RunSimulationSeconds(dt, match);
            }

            if (b.IsOperational)
            {
                b.Turret?.TickTurret(dt, match);
                // Runs construction, recovery and factory production.
                b.RunSimulationSeconds(dt, match);
            }
        }

        IPathfinder? pathfinder = match.Pathfinder;

        List<Robot> robots = new(match.GetRobots(side));
        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive)
            {
                continue;
            }

            StepRobotNavMovement(r, pathfinder, dt);

            if (r.Type == RobotType.Worker)
            {
                r.Worker?.TickWorker(dt, match);
            }
            else if (r.Type == RobotType.CombatRobot)
            {
                r.Combat?.TickCombat(dt, match);
            }

            r.TickHqHealing(dt, match);
        }
    }

    private static void StepRobotNavMovement(Robot robot, IPathfinder? pathfinder, float dt)
    {
        MoveToTarget? mover = robot.Mover;
        if (mover == null || !mover.IsMoving || !mover.NavigationEnabled)
        {
            return;
        }

        Vector3 target = mover.CurrentDestination;
        Vector3 current = robot.IsInsideTree() ? robot.GlobalPosition : robot.Position;
        const float stopDist = 0.5f;
        float speed = Mathf.Max(0.1f, robot.MoveSpeed > 0f ? robot.MoveSpeed : 3.5f);

        Vector3 toTarget = target - current;
        toTarget.Y = 0f;
        if (toTarget.Length() <= stopDist + 0.05f)
        {
            mover.Stop();
            return;
        }

        Vector3 nextPos = current;
        float remainingStep = speed * dt;

        Vector3[]? path = pathfinder != null
            ? MoveToTarget.FindPath(pathfinder, current, target)
            : null;

        if (path != null && path.Length >= 2)
        {
            Vector3 cursor = current;
            for (int i = 1; i < path.Length && remainingStep > 0.001f; i++)
            {
                Vector3 corner = path[i];
                Vector3 seg = corner - cursor;
                seg.Y = 0f;
                float segLen = seg.Length();
                if (segLen <= 0.0001f)
                {
                    continue;
                }

                if (segLen <= remainingStep)
                {
                    cursor = corner;
                    remainingStep -= segLen;
                }
                else
                {
                    cursor += (seg / segLen) * remainingStep;
                    remainingStep = 0f;
                }
            }
            nextPos = cursor;
        }
        else
        {
            float dist = toTarget.Length();
            nextPos = dist <= remainingStep ? target : current + (toTarget / dist) * remainingStep;
        }

        Vector3 finalPos = MoveToTarget.TrySampleNavMesh(pathfinder, nextPos, 2.5f, out Vector3 sampled)
            ? sampled
            : nextPos;

        if (robot.IsInsideTree())
        {
            robot.GlobalPosition = finalPos;
        }
        else
        {
            robot.Position = finalPos;
        }

        Vector3 remaining = target - finalPos;
        remaining.Y = 0f;
        if (remaining.Length() <= stopDist + 0.1f)
        {
            mover.Stop();
        }
    }
}
