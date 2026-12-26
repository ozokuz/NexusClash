using System.Collections.Generic;
using System.Linq;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Orders;

namespace NexusClash.Player;

/// <summary>Right-clicks on an own building with work to do by hand: the selected Units that build turn the wheel of a Generator whose fire went out, or empty a catcher.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What a right-click on <paramref name="building"/> does when it has work to do by hand; empty when it hasn't, or nobody who builds is selected.</summary>
    public string HandWorkHintFor(Building? building) => SelectedBuilders().Count == 0 ? string.Empty : HandWorkAt(building) switch
    {
        MatchOrderKind.StartGenerator => $"Right-click to turn the wheel of the {building!.DisplayName}",
        MatchOrderKind.EmptyCatcher => $"Right-click to empty the {building!.DisplayName}",
        _ => string.Empty,
    };

    private MatchOrderKind? HandWorkAt(Building? building) =>
        building is not { IsAlive: true, IsUnderConstruction: false } || building.Side != LocalSide ? null
        : building.Shown?.Power?.Detail?.ColdStart != null ? MatchOrderKind.StartGenerator
        : building.Shown?.KnowHow?.CaughtPercent > 0 ? MatchOrderKind.EmptyCatcher : null;

    /// <summary>Takes a right-click on the own <paramref name="building"/> as an Order to do that work; false when it has none, or nobody selected builds.</summary>
    private bool TryRightClickHandWork(Building building)
    {
        if (HandWorkAt(building) is not MatchOrderKind work || RefusalToGiveOrders() != null || ActiveMatch is not MatchController match || SelectedBuilders() is not { Count: > 0 } able)
        {
            return false;
        }

        SetRetrainJob(null);
        PingOrder(work, building, building.GlobalPosition);
        match.Submit(
            MatchOrder.ForUnits(work, LocalSide, [.. able.Select(unit => unit.Id)], building.Id),
            outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        return true;
    }
}
