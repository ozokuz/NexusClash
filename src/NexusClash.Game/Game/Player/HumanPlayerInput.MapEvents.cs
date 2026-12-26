using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.World;
using NexusClash.World.MapEvents;

namespace NexusClash.Player;

/// <summary>Goods for a Map event from the local player: a right-click on what wants them, or a button on its card, sends every selected Worker there with them.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What a right-click at <paramref name="point"/> of <paramref name="place"/> does; empty without a selected Worker or an event that takes Goods.</summary>
    public string EventHintFor(EventPlace place, Vector3 point)
    {
        if (ActiveMatch is not { HasMatchEnded: false } match || WantedAt(match, place, point) is not DefinitionId good || SelectedCarriers(match).Count is not (> 0 and int workers))
        {
            return string.Empty;
        }

        return $"Right-click to have {(workers == 1 ? "it" : $"all {workers}")} bring {match.Config.Goods.GetDisplayName(good)}";
    }

    /// <summary>Sends the selected Workers to the open event with <paramref name="good"/>, or says why not.</summary>
    public void SendToEvent(DefinitionId good)
    {
        if (ActiveMatch is not MatchController match || match.LastView?.Events is not { Current: { IsOpen: true } current } events)
        {
            return;
        }

        if (RefusalToGiveOrders() is string refusal)
        {
            match.ReportRefusal(refusal);
            return;
        }

        List<Unit> workers = SelectedCarriers(match);
        if (workers.Count == 0)
        {
            match.ReportRefusal("Select the Workers to send first");
            return;
        }

        SetRetrainJob(null);
        if (current.Grounds.Count > 0)
        {
            PingOrder(MatchOrderKind.DeliverToEvent, null, events.Grounds[current.Grounds[0]].Position.ToGodot());
        }

        match.Submit(MatchOrder.DeliverToEvent(LocalSide, [.. workers.Select(unit => unit.Id)], current.Id, good), outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
    }

    /// <summary>Takes a right-click at <paramref name="point"/> of <paramref name="place"/> as an Order to bring what is wanted there; false when nothing is or nobody selected can, so the click means the ground.</summary>
    private bool TryRightClickEvent(EventPlace place, Vector3 point)
    {
        if (RefusalToGiveOrders() != null || ActiveMatch is not MatchController match || WantedAt(match, place, point) is not DefinitionId good || SelectedCarriers(match).Count == 0)
        {
            return false;
        }

        SendToEvent(good);
        return true;
    }

    /// <summary>The Good for a click at <paramref name="point"/>: what is wanted right there while there is room for it.</summary>
    private static DefinitionId? WantedAt(MatchController match, EventPlace place, Vector3 point) =>
        place.Shown?.Contest is FillHoldsView view && place.GoodAt(point) is DefinitionId good && view.Holds.Any(hold => hold.Good == good && hold.Count < hold.Room) ? good : null;

    private List<Unit> SelectedCarriers(MatchController match) => match.Definitions is not MatchDefinitions definitions ? []
        : [.. _selection.SelectedUnits.Where(unit => unit.Shown is UnitView { Detail.Hero: null } shown && definitions.GetUnit(shown.Definition).Gathering != null)];
}
