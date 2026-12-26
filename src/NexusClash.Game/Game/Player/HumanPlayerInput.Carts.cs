using System.Collections.Generic;
using System.Linq;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.World.Carts;

namespace NexusClash.Player;

/// <summary>Right-clicking a Cart: a rival's is attacked, one of the player's own gets the nearest selected Worker to pull it, and fighters walk along with a convoy.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>False when nobody selected can do anything with it: the click then goes to the ground under it.</summary>
    private bool TryRightClickCart(CartVisual clicked)
    {
        if (clicked.View is not CartView cart || ActiveMatch is not { Definitions: MatchDefinitions definitions } match || RefusalToGiveOrders() != null)
        {
            return false;
        }

        bool isRivals = !MatchController.AreAllied(match, cart.Side, LocalSide);
        if (!isRivals && cart.Side != LocalSide)
        {
            return false;
        }

        bool isConvoy = !isRivals && cart.IsInConvoy;
        List<EntityId> fighters = [.. _selection.SelectedUnits.Where(unit => isConvoy && unit.Shown is UnitView shown && definitions.GetUnit(shown.Definition).IsCombatUnit).Select(unit => unit.Id)];
        List<EntityId> able = [.. _selection.SelectedUnits
            .Where(unit => unit.Shown is UnitView shown && (isRivals ? definitions.GetUnit(shown.Definition).Weapon != null : definitions.GetUnit(shown.Definition).CanBuild))
            .Select(unit => unit.Id)];
        if (fighters.Count > 0)
        {
            able = fighters;
        }

        if (able.Count == 0)
        {
            return false;
        }

        SetRetrainJob(null);
        MatchOrder order = isRivals ? MatchOrder.ForUnits(MatchOrderKind.Attack, LocalSide, able, cart.Id)
            : fighters.Count > 0 ? MatchOrder.EscortConvoy(LocalSide, able, cart.Id)
            : MatchOrder.ForUnits(MatchOrderKind.PullCart, LocalSide, able, cart.Id);
        PingOrder(order.Kind, null, clicked.GlobalPosition);
        match.Submit(order, outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        return true;
    }
}
