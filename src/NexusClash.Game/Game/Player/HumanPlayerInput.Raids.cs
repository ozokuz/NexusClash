using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.World;
using NexusClash.World.Carts;

namespace NexusClash.Player;

/// <summary>
/// Raids from the local player, in a Match mode where Goods lie in stores: <see cref="GameActions.OtherOrderModifier"/> with a right-click on an enemy building or Cart sends the
/// selected fighters to rob it, or to take the Cart when their Side has a letter for that, while without it they attack it. A building needn't be in sight: they find out what is left of it.
/// </summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What <see cref="OtherClickTo"/> says of robbing or taking what is under the cursor; empty when nobody selected can or it is no enemy's.</summary>
    public string RaidHintFor(Node? hitNode, Vector3 hitPoint) =>
        ActiveMatch is { HasMatchEnded: false } && TryFindRaidTarget(hitNode, hitPoint, out _, out string name, out _) && ThievesOf(queued: false, orRaiders: true).Count > 0
            ? TakesCart(hitNode, queued: false) ? OtherClickTo("take the Cart") : OtherClickTo($"rob the {name}")
            : string.Empty;

    /// <summary>Takes a right-click for the other order as an Order to rob what was clicked; false when that is nothing to rob or nobody selected can.</summary>
    private bool TryRightClickRaid(Node hitNode, Vector3 hitPoint, bool queued, Vector2? cursorPos)
    {
        if (!TryFindRaidTarget(hitNode, hitPoint, out EntityId target, out _, out Vector3 at) || RefusalToGiveOrders() != null
            || ThievesOf(queued, orRaiders: true) is not { Count: > 0 } raiders)
        {
            return false;
        }

        SetRetrainJob(null);
        PingOrder(MatchOrderKind.Steal, PlayerWorldPicking.FindAncestor<Building>(hitNode), at);
        if (queued && !AnyCanTake(raiders, MatchOrderKind.Steal, out string refusal))
        {
            OrderRefusedAtCursor?.Invoke(refusal, cursorPos ?? GetViewport()?.GetMousePosition() ?? Vector2.Zero);
            return true;
        }

        MatchOrderKind kind = TakesCart(hitNode, queued) ? MatchOrderKind.TakeCart : MatchOrderKind.Steal;
        var order = MatchOrder.ForUnits(kind, LocalSide, [.. raiders.Select(unit => unit.Id)], target);
        MatchController match = ActiveMatch!;
        match.Submit(queued ? order with { Value = MatchOrder.QueuedFlag } : order, outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        return true;
    }

    /// <summary>True when an Order to rob what was clicked takes the whole Cart instead: the player's Side has a letter for that, and it can be driven. That can't wait behind other Orders.</summary>
    private bool TakesCart(Node? hitNode, bool queued) =>
        !queued && hitNode != null && PlayerWorldPicking.FindAncestor<CartVisual>(hitNode) is { View.IsBroken: false } && ActiveMatch?.EffectOf<TakeCarts>(LocalSide) != null;

    private bool TryFindRaidTarget(Node? hitNode, Vector3 hitPoint, out EntityId target, out string name, out Vector3 at)
    {
        (target, name, at) = (EntityId.None, string.Empty, Vector3.Zero);
        if (!GoodsLieInStores || hitNode == null)
        {
            return false;
        }

        if (PlayerWorldPicking.FindAncestor<CartVisual>(hitNode) is { View: { } cart } visual)
        {
            (target, name, at) = (cart.Id, "Cart", visual.GlobalPosition);
            return !MatchController.AreAllied(ActiveMatch, cart.Side, LocalSide);
        }

        if (PlayerWorldPicking.FindAncestor<Building>(hitNode) is not { IsAlive: true } building)
        {
            return TryFindRemembered(hitPoint, out target, out name, out at);
        }

        (target, name, at) = (building.Id, building.DisplayName, building.GlobalPosition);
        return building.Side != SideId.Neutral && !MatchController.AreAllied(ActiveMatch, building.Side, LocalSide);
    }

    /// <summary>The enemy building the player's Team remembers under <paramref name="point"/> in the Fog, where nothing is drawn that a click could hit.</summary>
    private bool TryFindRemembered(Vector3 point, out EntityId target, out string name, out Vector3 at)
    {
        (target, name, at) = (EntityId.None, string.Empty, Vector3.Zero);
        foreach (BuildingView building in ActiveMatch?.LastView?.Buildings ?? [])
        {
            Vector3 middle = building.Position.ToGodot();
            if (building.IsRemembered && building.Side != SideId.Neutral && !MatchController.AreAllied(ActiveMatch, building.Side, LocalSide)
                && Mathf.Abs(point.X - middle.X) <= building.Footprint.X * 0.5f && Mathf.Abs(point.Z - middle.Z) <= building.Footprint.Y * 0.5f)
            {
                (target, name, at) = (building.Id, MatchConfig.DisplayNameOf(building.Definition, ActiveMatch!.Config), middle);
                return true;
            }
        }

        return false;
    }
}
