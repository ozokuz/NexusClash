using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Simulation;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.World;

namespace NexusClash.Systems.Orders;

/// <summary>
/// The order path the human player and the Bot share: each Order for Robots is built from the
/// selection and submitted to the match, which checks and applies it (ADR 0009); the outcome comes
/// back as accepted and refused counts with the refusal's text.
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
        IssueGroupMove(robots, targetPosition, spacing, stoppingDistance, MatchOrders.Move);

    /// <summary>The body shared by Move and Attack-move: submits the Order, then reads where each Robot that took it is going.</summary>
    private static MoveOrderResult IssueGroupMove(
        IReadOnlyList<Robot>? robots,
        Vector3 targetPosition,
        float spacing,
        float stoppingDistance,
        Func<IReadOnlyList<Robot>, Vector3, float, float, MatchOrder> build)
    {
        OrderSummary summary = Submit(robots, null, null, list => build(list, targetPosition, spacing, stoppingDistance));
        List<Vector3> destinations = new();
        if (summary.Accepted > 0)
        {
            foreach (Robot robot in robots!)
            {
                if (robot != null && GodotObject.IsInstanceValid(robot) && robot.SimulationState is RobotState state && !robot.Simulation!.IsRobotIdle(robot.Id))
                {
                    destinations.Add(state.Mover.Destination.ToGodot());
                }
            }
        }

        return new MoveOrderResult(summary.Accepted, summary.Refused, summary.Reason, destinations);
    }

    public static AssignWorkerOrderResult IssueAssignWorkerOrder(Robot robot, Building station) =>
        robot == null ? new AssignWorkerOrderResult(0, 0, "No Robot selected") : IssueAssignWorkerOrder(new[] { robot }, station);

    public static AssignWorkerOrderResult IssueAssignWorkerOrder(IReadOnlyList<Robot> robots, Building station)
    {
        OrderSummary summary = Submit(robots, null, station, list => MatchOrders.ForRobots(MatchOrderKind.AssignWorker, list, station));
        return new AssignWorkerOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }

    public static BuildOrderResult IssueBuildOrder(Robot robot, Building site) =>
        robot == null ? new BuildOrderResult(0, 0, "No Robot selected") : IssueBuildOrder(new[] { robot }, site);

    public static BuildOrderResult IssueBuildOrder(IReadOnlyList<Robot> robots, Building site)
    {
        OrderSummary summary = Submit(robots, null, site, list => MatchOrders.ForRobots(MatchOrderKind.Build, list, site));
        return new BuildOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }

    public static DeliverCargoOrderResult IssueDeliverCargoOrder(Robot robot, Building station) =>
        robot == null ? new DeliverCargoOrderResult(0, 0, "No Robot selected") : IssueDeliverCargoOrder(new[] { robot }, station);

    public static DeliverCargoOrderResult IssueDeliverCargoOrder(IReadOnlyList<Robot> robots, Building station)
    {
        OrderSummary summary = Submit(robots, null, station, list => MatchOrders.ForRobots(MatchOrderKind.DeliverCargo, list, station));
        return new DeliverCargoOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }

    public static AttackOrderResult IssueAttackOrder(Robot? robot, SideEntity? target, MatchController? match = null) =>
        robot == null ? new AttackOrderResult(0, 0, "No Robot selected") : IssueAttackOrder(new[] { robot }, target, match);

    public static AttackOrderResult IssueAttackOrder(IReadOnlyList<Robot>? robots, SideEntity? target, MatchController? match = null)
    {
        OrderSummary summary = Submit(robots, match, target as Building, list => MatchOrders.ForRobots(MatchOrderKind.Attack, list, target));
        return new AttackOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }

    public static RearmOrderResult IssueRearmOrder(Robot? robot, Building? munitionsFactory = null, MatchController? match = null) =>
        robot == null ? new RearmOrderResult(0, 0, "No Robot selected") : IssueRearmOrder(new[] { robot }, munitionsFactory, match);

    public static RearmOrderResult IssueRearmOrder(IReadOnlyList<Robot>? robots, Building? munitionsFactory = null, MatchController? match = null)
    {
        OrderSummary summary = Submit(robots, match, munitionsFactory, list => MatchOrders.ForRobots(MatchOrderKind.Rearm, list, munitionsFactory));
        return new RearmOrderResult(summary.Accepted, summary.Refused, summary.Reason);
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

    /// <summary>
    /// Submits the order <paramref name="build"/> makes for the selection to the selection's match, as
    /// its own Side's; a refusal is worded for <paramref name="target"/>.
    /// </summary>
    private static OrderSummary Submit(
        IReadOnlyList<Robot>? robots, MatchController? match, Building? target, Func<IReadOnlyList<Robot>, MatchOrder> build, bool queued = false)
    {
        if (robots == null || robots.Count == 0)
        {
            return new OrderSummary(0, 0, "No Robots selected");
        }

        MatchController? controller = match ?? FirstMatchOf(robots);
        if (controller == null)
        {
            return new OrderSummary(0, robots.Count, "No valid Robots selected");
        }

        // The order applies on the next tick; a refusal is reported through the match then.
        controller.Submit(build(robots), outcome =>
        {
            string? cargo = null;
            string? stationGood = null;
            if (outcome.Rejection is OrderRejection.NoCargo or OrderRejection.NoCargoStation)
            {
                cargo = FirstWorkerOf(robots)?.Worker?.CargoType.ToString();
                if (target != null && target.Simulation != null && target.Simulation.TryGetStationGood(target.Id, out RawResourceType good))
                {
                    stationGood = good.ToString();
                }
            }

            controller.ReportRefusal(OrderRejectionText.Format(outcome, target, queued, cargo, stationGood));
        });
        return new OrderSummary(robots.Count, 0, string.Empty);
    }

    private static Robot? FirstWorkerOf(IReadOnlyList<Robot> robots)
    {
        foreach (Robot robot in robots)
        {
            if (robot != null && GodotObject.IsInstanceValid(robot) && robot.Worker != null)
            {
                return robot;
            }
        }

        return null;
    }

    private static MatchController? FirstMatchOf(IReadOnlyList<Robot> robots)
    {
        foreach (Robot robot in robots)
        {
            if (robot != null && GodotObject.IsInstanceValid(robot))
            {
                return MatchController.FindFor(robot);
            }
        }

        return null;
    }

    /// <summary>An order's outcome as the result structs carry it.</summary>
    private readonly record struct OrderSummary(int Accepted, int Refused, string Reason);
}
