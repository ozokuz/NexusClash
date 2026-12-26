using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Orders;
using NexusClash.World;

namespace NexusClash.Player;

/// <summary>Right-clicks on planned roads: the selected Units that build go to work on them.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What a right-click on the ground at <paramref name="point"/> does where the player has a road planned; empty without one or without a selected Unit that builds.</summary>
    public string RoadHintAt(Vector3 point) =>
        PlannedRoadAt(point) is (int, int) && SelectedBuilders().Count > 0 ? "Right-click to work on this road" : string.Empty;

    /// <summary>Takes a right-click at <paramref name="point"/> as an Order to work on the road planned there; false when there is none or nobody selected builds, so the click means the ground.</summary>
    private bool TryRightClickRoad(Vector3 point)
    {
        if (PlannedRoadAt(point) is not (int, int) cell || RefusalToGiveOrders() != null || ActiveMatch is not MatchController match)
        {
            return false;
        }

        List<Unit> able = SelectedBuilders();
        if (able.Count == 0)
        {
            return false;
        }

        SetRetrainJob(null);
        PingOrder(MatchOrderKind.WorkOnRoads, null, point);
        match.Submit(
            MatchOrder.WorkOnRoads(LocalSide, [.. able.Select(unit => unit.Id)], cell),
            outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        return true;
    }

    private (int X, int Z)? PlannedRoadAt(Vector3 point)
    {
        if (ActiveMatch is not { HasMatchEnded: false, LastView.Roads: { Plans.Count: > 0 } roads } match)
        {
            return null;
        }

        var grid = BuildGrid.For(match.StartSettings());
        return grid.TryCellAt(point.ToNumerics(), out int x, out int z) && roads.Plans.Any(plan => plan.Side == LocalSide && plan.Cell == (z * grid.CellsX) + x)
            ? (x, z)
            : null;
    }
}
