using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.World;

namespace NexusClash.Player;

/// <summary>A right-click at the gate of a channel sends one of the selected Units to shut or open it.</summary>
public sealed partial class HumanPlayerInput
{
    private const float GateClickReach = 2.5f;

    private bool TryRightClickGate(Vector3 point)
    {
        if (RefusalToGiveOrders() != null || ActiveMatch is not { LastView.Ground.Gates: { Count: > 0 } gates } match)
        {
            return false;
        }

        List<Unit> able = [.. _selection.SelectedUnits.Where(unit => unit.IsAlive && unit.Side == LocalSide)];
        foreach (GroundGateView gate in gates)
        {
            Vector3 place = gate.Place.ToGodot();
            if (able.Count == 0 || new Vector2(place.X - point.X, place.Z - point.Z).Length() > GateClickReach)
            {
                continue;
            }

            Unit nearest = able.MinBy(unit => unit.GlobalPosition.DistanceSquaredTo(place))!;
            PingOrder(MatchOrderKind.MoveGate, null, place);
            match.Submit(MatchOrder.MoveGate(LocalSide, [nearest.Id], gate.Place), outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
            return true;
        }

        return false;
    }
}
