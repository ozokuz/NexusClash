using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.World.Links;

namespace NexusClash.Player;

/// <summary>Right-clicking a rival's balloon in the air: whoever of the selected can shoot goes after it.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>False when nobody selected has a weapon, and for a balloon of the player's own Team: the click then goes to the ground under it.</summary>
    private bool TryRightClickBalloon(BalloonVisual clicked)
    {
        if (clicked.View is not { InAir: not null } link || ActiveMatch is not { Definitions: MatchDefinitions definitions } match || RefusalToGiveOrders() != null
            || MatchController.AreAllied(match, link.Side, LocalSide))
        {
            return false;
        }

        List<EntityId> able = [.. _selection.SelectedUnits.Where(unit => unit.Shown is UnitView shown && definitions.GetUnit(shown.Definition).Weapon != null).Select(unit => unit.Id)];
        if (able.Count == 0)
        {
            return false;
        }

        SetRetrainJob(null);
        PingOrder(MatchOrderKind.Attack, null, clicked.GlobalPosition);
        match.Submit(MatchOrder.ForUnits(MatchOrderKind.Attack, LocalSide, able, link.Id), outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        return true;
    }
}
