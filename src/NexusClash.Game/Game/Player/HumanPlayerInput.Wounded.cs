using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.World.Wounded;

namespace NexusClash.Player;

/// <summary>Right-clicking one of the player's own who lies wounded: the selected Workers carry it to a bed, and those round it.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What a right-click on <paramref name="clicked"/> does; empty when nothing.</summary>
    public string WoundedHintFor(WoundedVisual clicked) => CarriersFor(clicked).Count > 0
        ? $"Right-click to carry the {MatchConfig.DisplayNameOf(clicked.View!.Definition, ActiveMatch!.Config)} to a bed ({clicked.View.SecondsLeft} s left)"
        : string.Empty;

    /// <summary>False for one of somebody else's and when no Worker is selected: the click then goes to the ground under it.</summary>
    private bool TryRightClickWounded(WoundedVisual clicked)
    {
        if (RefusalToGiveOrders() != null || CarriersFor(clicked) is not { Count: > 0 } able)
        {
            return false;
        }

        SetRetrainJob(null);
        PingOrder(MatchOrderKind.FetchWounded, null, clicked.GlobalPosition);
        MatchController match = ActiveMatch!;
        match.Submit(MatchOrder.FetchWounded(LocalSide, able, clicked.View!.Id), outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        return true;
    }

    private List<EntityId> CarriersFor(WoundedVisual clicked) =>
        clicked.View is not WoundedView wounded || !wounded.Carrier.IsNone || wounded.Side != LocalSide || ActiveMatch is not { HasMatchEnded: false, Definitions: MatchDefinitions definitions } ? []
        : [.. _selection.SelectedUnits.Where(unit => unit is { IsAlive: true, Shown: UnitView shown } && shown.Side == LocalSide && definitions.GetUnit(shown.Definition).CanBuild).Select(unit => unit.Id)];
}
