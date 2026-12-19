using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Entities.Robots;
using NexusClash.Entities;
using NexusClash.Match;

namespace NexusClash.Systems.Orders;

/// <summary>
/// Shared command path used by both the human player and the Bot to issue validated
/// navigation move orders, Worker Resource Station assignments, Deliver Cargo orders,
/// construction orders, and interaction-edge path queries.
/// </summary>
public static partial class RobotCommandService
{
    public static MoveOrderResult IssueMoveOrder(Robot? robot, Vector3 targetPosition, float stoppingDistance = 0.5f)
    {
        if (robot == null)
        {
            return new MoveOrderResult(0, 0, "No Robot selected", Array.Empty<Vector3>());
        }

        return IssueMoveOrder(new[] { robot }, targetPosition, -1f, stoppingDistance);
    }

    public static MoveOrderResult IssueMoveOrder(
        IReadOnlyList<Robot>? robots,
        Vector3 targetPosition,
        float spacing = -1f,
        float stoppingDistance = 0.5f) =>
        IssueGroupMove(robots, targetPosition, spacing, stoppingDistance, MatchOrder.Move, StartMove);

    private static void StartMove(Robot robot, Vector3 destination, Vector3[]? path, float stoppingDistance)
    {
        ReplaceOrders(robot);
        robot.Worker?.CancelAssignmentForMoveOrder();
        robot.Combat?.CancelOrdersForMoveOrder();
        robot.Mover!.TryMoveToValidated(destination, path, stoppingDistance);
    }

    /// <summary>
    /// The body shared by Move and Attack-move: records the Order, then sends one Robot straight to
    /// the point, or spreads a group over distinct reachable slots around it, starting each with
    /// <paramref name="start"/>.
    /// </summary>
    private static MoveOrderResult IssueGroupMove(
        IReadOnlyList<Robot>? robots,
        Vector3 targetPosition,
        float spacing,
        float stoppingDistance,
        Func<IReadOnlyList<Robot>, Vector3, float, float, MatchOrder> recordAs,
        Action<Robot, Vector3, Vector3[]?, float> start)
    {
        if (robots == null || robots.Count == 0)
        {
            return new MoveOrderResult(0, 0, "No Robots selected", Array.Empty<Vector3>());
        }

        var activeMatch = MatchController.FindFor(robots[0]);
        if (activeMatch != null && activeMatch.HasMatchEnded)
        {
            return new MoveOrderResult(0, robots.Count, "Match has ended", Array.Empty<Vector3>());
        }

        activeMatch?.RecordOrder(recordAs(robots, targetPosition, spacing, stoppingDistance));

        List<Robot> validRobots = new(robots.Count);
        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r != null && GodotObject.IsInstanceValid(r) && r.IsAlive && r.Mover != null && !validRobots.Contains(r))
            {
                validRobots.Add(r);
            }
        }

        if (validRobots.Count == 0)
        {
            return new MoveOrderResult(0, 0, "No valid Robots selected", Array.Empty<Vector3>());
        }

        // Single robot: validate directly against the requested target.
        if (validRobots.Count == 1)
        {
            Robot single = validRobots[0];
            if (!single.Mover!.TryValidateDestination(targetPosition, out Vector3 sampled, out Vector3[]? path))
            {
                return new MoveOrderResult(0, 1, "Destination unreachable", Array.Empty<Vector3>());
            }

            start(single, sampled, path, stoppingDistance);
            return new MoveOrderResult(1, 0, string.Empty, new[] { sampled });
        }

        // Group move: first confirm the target area itself is near walkable navigation.
        MoveToTarget firstMover = validRobots[0].Mover!;
        if (!MoveToTarget.TrySampleNavMesh(firstMover.ResolveNavigationMap(), targetPosition, firstMover.GetSampleRadius(), out Vector3 anchor))
        {
            return new MoveOrderResult(0, validRobots.Count, "Destination unreachable", Array.Empty<Vector3>());
        }

        List<Vector3> candidateOffsets = OrderNavigationPoints.BuildGroupCandidateOffsets(
            validRobots.Count, GroupSpacing.Resolve(spacing, activeMatch));
        List<Vector3> claimedDestinations = new(validRobots.Count);
        int rejected = 0;
        foreach (Robot robot in validRobots)
        {
            if (OrderNavigationPoints.TryFindDistinctReachableSlot(
                robot.Mover!, anchor, candidateOffsets, claimedDestinations, out Vector3 destination, out Vector3[]? path))
            {
                start(robot, destination, path, stoppingDistance);
                claimedDestinations.Add(destination);
            }
            else
            {
                rejected++;
            }
        }

        int accepted = claimedDestinations.Count;
        string reason = accepted == 0
            ? "Destination unreachable"
            : rejected > 0
                ? $"{rejected} Robot(s) could not reach destination"
                : string.Empty;
        return new MoveOrderResult(accepted, rejected, reason, claimedDestinations);
    }

    public static AssignWorkerOrderResult IssueAssignWorkerOrder(Robot robot, Building station)
    {
        if (robot == null)
        {
            return new AssignWorkerOrderResult(0, 0, "No Robot selected");
        }

        return IssueAssignWorkerOrder(new[] { robot }, station);
    }

    public static AssignWorkerOrderResult IssueAssignWorkerOrder(IReadOnlyList<Robot> robots, Building station)
    {
        if (robots == null || robots.Count == 0)
        {
            return new AssignWorkerOrderResult(0, 0, "No Robots selected");
        }

        var activeMatch = MatchController.FindFor(robots[0]);
        if (activeMatch != null && activeMatch.HasMatchEnded)
        {
            return new AssignWorkerOrderResult(0, robots.Count, "Match has ended");
        }

        activeMatch?.RecordOrder(MatchOrder.ForRobots(MatchOrderKind.AssignWorker, robots, station));

        if (station == null || !GodotObject.IsInstanceValid(station) || !station.IsAlive || !station.IsResourceStation)
        {
            return new AssignWorkerOrderResult(0, robots.Count, "Not a Resource Station");
        }

        if (station.IsUnderConstruction)
        {
            return new AssignWorkerOrderResult(0, robots.Count, "Station under construction");
        }

        int accepted = 0;
        int rejected = 0;
        string lastFailure = string.Empty;

        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive)
            {
                continue;
            }

            if (robot.Type != RobotType.Worker || robot.Side != station.Side)
            {
                rejected++;
                if (string.IsNullOrEmpty(lastFailure))
                {
                    lastFailure = "Only Workers can work Resource Stations";
                }
                continue;
            }

            WorkerBehavior? worker = robot.Worker;
            string reason = string.Empty;
            if (worker != null && worker.TryAssignToStation(station, out reason))
            {
                ReplaceOrders(robot);
                accepted++;
            }
            else
            {
                rejected++;
                if (!string.IsNullOrEmpty(reason))
                {
                    lastFailure = reason;
                }
            }
        }

        if (accepted == 0)
        {
            return new AssignWorkerOrderResult(0, rejected, string.IsNullOrEmpty(lastFailure) ? "Cannot assign Workers" : lastFailure);
        }

        string summaryReason = rejected > 0
            ? (string.IsNullOrEmpty(lastFailure) ? $"{rejected} Robot(s) could not be assigned" : lastFailure)
            : string.Empty;

        return new AssignWorkerOrderResult(accepted, rejected, summaryReason);
    }

    public static BuildOrderResult IssueBuildOrder(Robot robot, Building site)
    {
        if (robot == null)
        {
            return new BuildOrderResult(0, 0, "No Robot selected");
        }

        return IssueBuildOrder(new[] { robot }, site);
    }

    public static BuildOrderResult IssueBuildOrder(IReadOnlyList<Robot> robots, Building site)
    {
        if (robots == null || robots.Count == 0)
        {
            return new BuildOrderResult(0, 0, "No Robots selected");
        }

        var activeMatch = MatchController.FindFor(robots[0]);
        if (activeMatch != null && activeMatch.HasMatchEnded)
        {
            return new BuildOrderResult(0, robots.Count, "Match has ended");
        }

        activeMatch?.RecordOrder(MatchOrder.ForRobots(MatchOrderKind.Build, robots, site));

        if (site == null || !GodotObject.IsInstanceValid(site) || !site.IsAlive)
        {
            return new BuildOrderResult(0, robots.Count, "Invalid Construction site");
        }

        if (!site.IsUnderConstruction)
        {
            return new BuildOrderResult(0, robots.Count, "Building already complete");
        }

        int accepted = 0;
        int rejected = 0;
        string lastFailure = string.Empty;

        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive)
            {
                continue;
            }

            if (robot.Type != RobotType.Worker)
            {
                rejected++;
                if (string.IsNullOrEmpty(lastFailure))
                {
                    lastFailure = "Only Workers can build";
                }
                continue;
            }

            if (robot.Side != site.Side)
            {
                rejected++;
                if (string.IsNullOrEmpty(lastFailure))
                {
                    lastFailure = "Cannot build enemy building";
                }
                continue;
            }

            WorkerBehavior? worker = robot.Worker;
            string reason = string.Empty;
            if (worker != null && worker.TryAssignToConstructionSite(site, out reason))
            {
                ReplaceOrders(robot);
                accepted++;
            }
            else
            {
                rejected++;
                if (!string.IsNullOrEmpty(reason))
                {
                    lastFailure = reason;
                }
            }
        }

        if (accepted == 0)
        {
            return new BuildOrderResult(0, rejected, string.IsNullOrEmpty(lastFailure) ? "Cannot build site" : lastFailure);
        }

        string summaryReason = rejected > 0
            ? (string.IsNullOrEmpty(lastFailure) ? $"{rejected} Robot(s) could not build site" : lastFailure)
            : string.Empty;

        return new BuildOrderResult(accepted, rejected, summaryReason);
    }

    public static DeliverCargoOrderResult IssueDeliverCargoOrder(Robot robot, Building station)
    {
        if (robot == null)
        {
            return new DeliverCargoOrderResult(0, 0, "No Robot selected");
        }

        return IssueDeliverCargoOrder(new[] { robot }, station);
    }

    public static DeliverCargoOrderResult IssueDeliverCargoOrder(IReadOnlyList<Robot> robots, Building station)
    {
        if (robots == null || robots.Count == 0)
        {
            return new DeliverCargoOrderResult(0, 0, "No Robots selected");
        }

        var activeMatch = MatchController.FindFor(robots[0]);
        if (activeMatch != null && activeMatch.HasMatchEnded)
        {
            return new DeliverCargoOrderResult(0, robots.Count, "Match has ended");
        }

        activeMatch?.RecordOrder(MatchOrder.ForRobots(MatchOrderKind.DeliverCargo, robots, station));

        if (station == null || !GodotObject.IsInstanceValid(station) || !station.IsAlive || !station.IsResourceStation)
        {
            return new DeliverCargoOrderResult(0, robots.Count, "Not a Resource Station");
        }

        if (station.IsUnderConstruction)
        {
            return new DeliverCargoOrderResult(0, robots.Count, "Station under construction");
        }

        int accepted = 0;
        int rejected = 0;
        string lastFailure = string.Empty;

        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive)
            {
                continue;
            }

            if (robot.Type != RobotType.Worker || robot.Side != station.Side)
            {
                rejected++;
                if (string.IsNullOrEmpty(lastFailure))
                {
                    lastFailure = "Only Workers can deliver cargo";
                }
                continue;
            }

            WorkerBehavior? worker = robot.Worker;
            string reason = string.Empty;
            if (worker != null && worker.TryDeliverCargo(station, out reason))
            {
                ReplaceOrders(robot);
                accepted++;
            }
            else
            {
                rejected++;
                if (!string.IsNullOrEmpty(reason))
                {
                    lastFailure = reason;
                }
            }
        }

        if (accepted == 0)
        {
            return new DeliverCargoOrderResult(0, rejected, string.IsNullOrEmpty(lastFailure) ? "Cannot deliver cargo" : lastFailure);
        }

        string summaryReason = rejected > 0
            ? (string.IsNullOrEmpty(lastFailure) ? $"{rejected} Robot(s) could not deliver cargo" : lastFailure)
            : string.Empty;

        return new DeliverCargoOrderResult(accepted, rejected, summaryReason);
    }

    public static AttackOrderResult IssueAttackOrder(Robot? robot, SideEntity? target, MatchController? match = null)
    {
        if (robot == null)
        {
            return new AttackOrderResult(0, 0, "No Robot selected");
        }

        return IssueAttackOrder(new[] { robot }, target, match);
    }

    public static AttackOrderResult IssueAttackOrder(IReadOnlyList<Robot>? robots, SideEntity? target, MatchController? match = null)
    {
        if (robots == null || robots.Count == 0)
        {
            return new AttackOrderResult(0, 0, "No Robots selected");
        }

        MatchController? controller = match ?? MatchController.FindFor(robots[0]);
        if (controller != null && controller.HasMatchEnded)
        {
            return new AttackOrderResult(0, robots.Count, "Match has ended");
        }

        controller?.RecordOrder(MatchOrder.ForRobots(MatchOrderKind.Attack, robots, target));

        if (target == null || !GodotObject.IsInstanceValid(target) || !target.IsAlive || !target.IsInsideTree())
        {
            return new AttackOrderResult(0, robots.Count, "Invalid target");
        }

        int accepted = 0;
        int rejected = 0;
        string lastFailure = string.Empty;

        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive)
            {
                continue;
            }

            if (MatchController.AreAllied(controller, robot.Side, target.Side))
            {
                rejected++;
                if (string.IsNullOrEmpty(lastFailure))
                {
                    lastFailure = "Cannot attack friendly entity";
                }
                continue;
            }

            string reason = string.Empty;
            bool robotAccepted = false;
            if (robot.Type == RobotType.CombatRobot)
            {
                CombatRobotLogic? combat = robot.Combat;
                robotAccepted = combat != null && combat.TryIssueAttackOrder(target, out reason, controller);
            }
            else if (robot.Type == RobotType.Worker)
            {
                WorkerBehavior? worker = robot.Worker;
                robotAccepted = worker != null && worker.TryIssueAttackOrder(target, out reason, controller);
            }
            else
            {
                reason = "Robot cannot attack";
            }

            if (robotAccepted)
            {
                ReplaceOrders(robot);
                accepted++;
            }
            else
            {
                rejected++;
                if (!string.IsNullOrEmpty(reason))
                {
                    lastFailure = reason;
                }
            }
        }

        if (accepted == 0)
        {
            return new AttackOrderResult(0, rejected, string.IsNullOrEmpty(lastFailure) ? "Cannot attack target" : lastFailure);
        }

        string summaryReason = rejected > 0
            ? (string.IsNullOrEmpty(lastFailure) ? $"{rejected} Robot(s) could not attack target" : lastFailure)
            : string.Empty;

        return new AttackOrderResult(accepted, rejected, summaryReason);
    }

    public static RearmOrderResult IssueRearmOrder(Robot? robot, Building? munitionsFactory = null, MatchController? match = null)
    {
        if (robot == null)
        {
            return new RearmOrderResult(0, 0, "No Robot selected");
        }

        return IssueRearmOrder(new[] { robot }, munitionsFactory, match);
    }

    public static RearmOrderResult IssueRearmOrder(IReadOnlyList<Robot>? robots, Building? munitionsFactory = null, MatchController? match = null)
    {
        if (robots == null || robots.Count == 0)
        {
            return new RearmOrderResult(0, 0, "No Robots selected");
        }

        MatchController? controller = match ?? MatchController.FindFor(robots[0]);
        if (controller != null && controller.HasMatchEnded)
        {
            return new RearmOrderResult(0, robots.Count, "Match has ended");
        }

        controller?.RecordOrder(MatchOrder.ForRobots(MatchOrderKind.Rearm, robots, munitionsFactory));

        if (munitionsFactory != null)
        {
            if (!GodotObject.IsInstanceValid(munitionsFactory) || !munitionsFactory.IsAlive || munitionsFactory.Type != BuildingType.MunitionsFactory)
            {
                return new RearmOrderResult(0, robots.Count, "Not a Munitions Factory");
            }

            if (munitionsFactory.IsUnderConstruction)
            {
                return new RearmOrderResult(0, robots.Count, "Munitions Factory under construction");
            }
        }

        int accepted = 0;
        int rejected = 0;
        int alreadyFull = 0;
        string lastFailure = string.Empty;

        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive)
            {
                continue;
            }

            if (robot.Type != RobotType.CombatRobot || (munitionsFactory != null && robot.Side != munitionsFactory.Side))
            {
                rejected++;
                if (string.IsNullOrEmpty(lastFailure))
                {
                    lastFailure = "Only Combat robots can rearm";
                }
                continue;
            }

            CombatRobotLogic? combat = robot.Combat;
            if (combat != null && combat.IsMagazineFull)
            {
                alreadyFull++;
                continue;
            }

            string reason = string.Empty;
            if (combat != null && combat.TryIssueRearmOrder(munitionsFactory, out reason, controller))
            {
                ReplaceOrders(robot);
                accepted++;
            }
            else
            {
                rejected++;
                if (!string.IsNullOrEmpty(reason))
                {
                    lastFailure = reason;
                }
            }
        }

        if (accepted == 0)
        {
            if (rejected == 0 && alreadyFull > 0)
            {
                return new RearmOrderResult(0, alreadyFull, "Magazine already full");
            }

            return new RearmOrderResult(0, rejected, string.IsNullOrEmpty(lastFailure) ? "Cannot rearm" : lastFailure);
        }

        string summaryReason = rejected > 0
            ? (string.IsNullOrEmpty(lastFailure) ? $"{rejected} Robot(s) could not rearm" : lastFailure)
            : string.Empty;

        return new RearmOrderResult(accepted, rejected, summaryReason);
    }

    public static bool TryFindAttackPoint(
        MoveToTarget? mover,
        SideEntity? target,
        float weaponRange,
        out Vector3 sampledPoint,
        out Vector3[]? validPath)
    {
        return OrderNavigationPoints.TryFindAttackPoint(mover, target, weaponRange, out sampledPoint, out validPath);
    }

    public static bool TryFindInteractionPoint(
        MoveToTarget? mover,
        Building? target,
        float interactionReach,
        out Vector3 sampledPoint,
        out Vector3[]? validPath)
    {
        return OrderNavigationPoints.TryFindInteractionPoint(mover, target, interactionReach, out sampledPoint, out validPath);
    }

    public static bool TryFindInteractionPoint(
        MoveToTarget? mover,
        Deposit? target,
        float interactionReach,
        out Vector3 sampledPoint,
        out Vector3[]? validPath)
    {
        return OrderNavigationPoints.TryFindInteractionPoint(mover, target, interactionReach, out sampledPoint, out validPath);
    }
}
