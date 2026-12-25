using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.World;

namespace NexusClash.Systems.Orders;

/// <summary>
/// The order path the human player and the Bot share: each Order for Units is built from the
/// selection and submitted to the match, which checks and applies it (ADR 0009); the outcome comes
/// back as accepted and refused counts with the refusal's text.
/// </summary>
public static partial class UnitCommandService
{
    public static MoveOrderResult IssueMoveOrder(Unit? unit, Vector3 targetPosition, float? stoppingDistance = null)
    {
        if (unit == null)
        {
            return new MoveOrderResult(0, 0, "No Unit selected");
        }

        return IssueMoveOrder(new[] { unit }, targetPosition, -1f, stoppingDistance);
    }

    public static MoveOrderResult IssueMoveOrder(
        IReadOnlyList<Unit>? units,
        Vector3 targetPosition,
        float spacing = -1f,
        float? stoppingDistance = null) =>
        IssueGroupMove(units, targetPosition, spacing, stoppingDistance, MatchOrders.Move);

    /// <summary>
    /// The body shared by Move and Attack-move: submits the Order; it applies on the Host's next tick.
    /// Without <paramref name="stoppingDistance"/> the Units stop at the match rules' Move stopping distance.
    /// </summary>
    private static MoveOrderResult IssueGroupMove(
        IReadOnlyList<Unit>? units,
        Vector3 targetPosition,
        float spacing,
        float? stoppingDistance,
        Func<IReadOnlyList<Unit>, Vector3, float, float, MatchOrder> build)
    {
        OrderSummary summary = Submit(
            units, null, null, list => build(list, targetPosition, spacing, stoppingDistance ?? MoveStoppingDistanceOf(null, list)));
        return new MoveOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }

    public static AssignWorkerOrderResult IssueAssignWorkerOrder(Unit unit, Building station) =>
        unit == null ? new AssignWorkerOrderResult(0, 0, "No Unit selected") : IssueAssignWorkerOrder(new[] { unit }, station);

    public static AssignWorkerOrderResult IssueAssignWorkerOrder(IReadOnlyList<Unit> units, Building station)
    {
        OrderSummary summary = Submit(units, null, station, list => MatchOrders.ForUnits(MatchOrderKind.AssignWorker, list, station));
        return new AssignWorkerOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }

    public static BuildOrderResult IssueBuildOrder(Unit unit, Building site) =>
        unit == null ? new BuildOrderResult(0, 0, "No Unit selected") : IssueBuildOrder(new[] { unit }, site);

    public static BuildOrderResult IssueBuildOrder(IReadOnlyList<Unit> units, Building site)
    {
        OrderSummary summary = Submit(units, null, site, list => MatchOrders.ForUnits(MatchOrderKind.Build, list, site));
        return new BuildOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }

    public static DeliverCargoOrderResult IssueDeliverCargoOrder(Unit unit, Building station) =>
        unit == null ? new DeliverCargoOrderResult(0, 0, "No Unit selected") : IssueDeliverCargoOrder(new[] { unit }, station);

    public static DeliverCargoOrderResult IssueDeliverCargoOrder(IReadOnlyList<Unit> units, Building station)
    {
        OrderSummary summary = Submit(units, null, station, list => MatchOrders.ForUnits(MatchOrderKind.DeliverCargo, list, station));
        return new DeliverCargoOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }

    public static AttackOrderResult IssueAttackOrder(Unit? unit, SideEntity? target, MatchController? match = null) =>
        unit == null ? new AttackOrderResult(0, 0, "No Unit selected") : IssueAttackOrder(new[] { unit }, target, match);

    public static AttackOrderResult IssueAttackOrder(IReadOnlyList<Unit>? units, SideEntity? target, MatchController? match = null)
    {
        OrderSummary summary = Submit(units, match, target as Building, list => MatchOrders.ForUnits(MatchOrderKind.Attack, list, target));
        return new AttackOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }

    public static RearmOrderResult IssueRearmOrder(Unit? unit, Building? munitionsFactory = null, MatchController? match = null) =>
        unit == null ? new RearmOrderResult(0, 0, "No Unit selected") : IssueRearmOrder(new[] { unit }, munitionsFactory, match);

    public static RearmOrderResult IssueRearmOrder(IReadOnlyList<Unit>? units, Building? munitionsFactory = null, MatchController? match = null)
    {
        OrderSummary summary = Submit(units, match, munitionsFactory, list => MatchOrders.ForUnits(MatchOrderKind.Rearm, list, munitionsFactory));
        return new RearmOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }

    /// <summary>
    /// Submits the order <paramref name="build"/> makes for the selection to the selection's match, as
    /// its own Side's; a refusal is worded for <paramref name="target"/>.
    /// </summary>
    private static OrderSummary Submit(
        IReadOnlyList<Unit>? units, MatchController? match, Building? target, Func<IReadOnlyList<Unit>, MatchOrder> build, bool queued = false)
    {
        if (units == null || units.Count == 0)
        {
            return new OrderSummary(0, 0, "No Units selected");
        }

        MatchController? controller = match ?? FirstMatchOf(units);
        if (controller == null)
        {
            return new OrderSummary(0, units.Count, "No valid Units selected");
        }

        // The order applies on the next tick; a refusal is reported through the match then.
        controller.Submit(build(units), outcome =>
        {
            // Those a crew has no place for keep to what they do: with the others inside, nothing went wrong.
            if (outcome is { Rejection: OrderRejection.CrewFull, Applied: true })
            {
                return;
            }

            string? cargo = null;
            string? stationGood = null;
            if (outcome.Rejection is OrderRejection.NoCargo or OrderRejection.NoCargoStation or OrderRejection.CannotGatherGood)
            {
                cargo = FirstWorkerOf(units)?.Worker?.CargoType is { } carried ? GoodCatalog.GetDisplayName(carried) : null;
                if (target != null && GodotObject.IsInstanceValid(target) && target.TryGetStationGood(out DefinitionId good))
                {
                    stationGood = GoodCatalog.GetDisplayName(good);
                }
            }

            string? rearmBuilding = FirstArmedOf(units)?.Combat?.RearmBuildingName;
            controller.ReportRefusal(OrderRejectionText.Format(outcome, target, queued, cargo, stationGood, rearmBuilding));
        });
        return new OrderSummary(units.Count, 0, string.Empty);
    }

    private static Unit? FirstWorkerOf(IReadOnlyList<Unit> units)
    {
        foreach (Unit unit in units)
        {
            if (unit != null && GodotObject.IsInstanceValid(unit) && unit.Worker != null)
            {
                return unit;
            }
        }

        return null;
    }

    /// <summary>The first Combat unit of <paramref name="units"/>, whose weapon's Good the Rearm refusals are worded for.</summary>
    private static Unit? FirstArmedOf(IReadOnlyList<Unit> units)
    {
        foreach (Unit unit in units)
        {
            if (unit != null && GodotObject.IsInstanceValid(unit) && unit.Combat?.WeaponGood != null)
            {
                return unit;
            }
        }

        return null;
    }

    /// <summary>The match rules' Move stopping distance in <paramref name="match"/>, or else the match <paramref name="units"/> are in.</summary>
    private static float MoveStoppingDistanceOf(MatchController? match, IReadOnlyList<Unit> units) =>
        (match ?? FirstMatchOf(units))?.Definitions?.Rules.MoveStoppingDistance ?? 0f;

    private static MatchController? FirstMatchOf(IReadOnlyList<Unit> units)
    {
        foreach (Unit unit in units)
        {
            if (unit != null && GodotObject.IsInstanceValid(unit))
            {
                return MatchController.FindFor(unit);
            }
        }

        return null;
    }

    /// <summary>An order's outcome as the result structs carry it.</summary>
    private readonly record struct OrderSummary(int Accepted, int Refused, string Reason);
}
