using System.Collections.Generic;
using System.Linq;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Orders;

namespace NexusClash.Player;

/// <summary>Right-clicks on an own Generator whose fire went out: the selected Units that build turn its wheel.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What a right-click on <paramref name="building"/> does when its fire is out; empty when it burns, is no Generator, or nobody who builds is selected.</summary>
    public string ColdStartHintFor(Building? building) =>
        NeedsColdStart(building) && SelectedBuilders().Count > 0 ? $"Right-click to turn the wheel of the {building!.DisplayName}" : string.Empty;

    private bool NeedsColdStart(Building? building) =>
        building is { IsAlive: true, IsUnderConstruction: false } && building.Side == LocalSide && building.Shown?.Power?.Detail?.ColdStart != null;

    /// <summary>Takes a right-click on the own <paramref name="building"/> as an Order to turn its wheel; false when it needs that not, or nobody selected builds.</summary>
    private bool TryRightClickColdGenerator(Building building)
    {
        if (!NeedsColdStart(building) || RefusalToGiveOrders() != null || ActiveMatch is not MatchController match || SelectedBuilders() is not { Count: > 0 } able)
        {
            return false;
        }

        SetRetrainJob(null);
        PingOrder(MatchOrderKind.StartGenerator, building, building.GlobalPosition);
        match.Submit(
            MatchOrder.ForUnits(MatchOrderKind.StartGenerator, LocalSide, [.. able.Select(unit => unit.Id)], building.Id),
            outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        return true;
    }
}
