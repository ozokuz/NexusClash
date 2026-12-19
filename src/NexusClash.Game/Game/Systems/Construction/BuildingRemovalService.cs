using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Construction;

/// <summary>
/// The Deconstruct, cancel-Deconstruct and Demolish Orders on a Side's own buildings and
/// Construction sites, shared by players, Bots and the LAN Host: each submits its Order to the
/// match, which checks and applies it, and words the refusal.
/// </summary>
public static class BuildingRemovalService
{
    public const string HqNeedsAnotherHqReason = OrderRejectionText.HqNeedsAnotherHq;
    public const string CannotDemolishHqReason = OrderRejectionText.CannotDemolishHq;
    public const string NotDeconstructingReason = OrderRejectionText.NotDeconstructing;
    public const string AlreadyDeconstructingReason = OrderRejectionText.AlreadyDeconstructing;
    public const string BuildingGoneReason = OrderRejectionText.BuildingGone;

    /// <summary>Orders <paramref name="building"/> taken apart; false with a reason when refused.</summary>
    public static bool TryDeconstruct(Building? building, MatchController? match, out string failureReason) =>
        TryApply(BuildingRemovalAction.Deconstruct, building, match, out failureReason);

    /// <summary>Stops a running Deconstruct at no cost.</summary>
    public static bool TryCancelDeconstruct(Building? building, MatchController? match, out string failureReason) =>
        TryApply(BuildingRemovalAction.CancelDeconstruct, building, match, out failureReason);

    /// <summary>Destroys <paramref name="building"/> at once with nothing back; false with a reason when refused.</summary>
    public static bool TryDemolish(Building? building, MatchController? match, out string failureReason) =>
        TryApply(BuildingRemovalAction.Demolish, building, match, out failureReason);

    /// <summary>Gives the removal Order <paramref name="action"/> on <paramref name="building"/> as its own Side's.</summary>
    public static bool TryApply(BuildingRemovalAction action, Building? building, MatchController? match, out string failureReason)
    {
        MatchController? controller = Resolve(building, match);
        if (!IsPresent(building, allowRemoteView: true) || controller == null)
        {
            failureReason = BuildingGoneReason;
            return false;
        }

        // A LAN Guest's own building is a view of the Host's: its order goes to the Host, whose match decides.
        if (!Check(KindOf(action), building, controller, allowRemoteView: true, out failureReason))
        {
            return false;
        }

        controller.Submit(MatchOrders.ForBuilding(KindOf(action), building!, 0), outcome =>
            controller.ReportRefusal(OrderRejectionText.Format(outcome, building)));
        return true;
    }

    /// <summary>Whether a Deconstruct of <paramref name="building"/> may start now, and why not, as the match view shows it, without giving the Order.</summary>
    public static bool CanDeconstruct(Building? building, MatchController? match, out string failureReason) =>
        Check(MatchOrderKind.Deconstruct, building, match, allowRemoteView: false, out failureReason);

    /// <summary>
    /// Whether <paramref name="building"/> may be Demolished now, and why not. With
    /// <paramref name="allowRemoteView"/> a LAN Guest's view of its own building is checked too
    /// (HQ and under-attack only), so its UI can ask to confirm before sending the Order to the Host.
    /// </summary>
    public static bool CanDemolish(Building? building, out string failureReason, bool allowRemoteView = false) =>
        Check(MatchOrderKind.Demolish, building, null, allowRemoteView, out failureReason);

    /// <summary>The refusal for a building still inside its under-attack window, with whole seconds left.</summary>
    public static string UnderAttackReason(Building building) =>
        OrderRejectionText.Format(MatchOrderKind.Demolish, OrderRejection.UnderAttack, building);

    private static bool Check(MatchOrderKind kind, Building? building, MatchController? match, bool allowRemoteView, out string failureReason)
    {
        if (!IsPresent(building, allowRemoteView))
        {
            failureReason = BuildingGoneReason;
            return false;
        }

        // Judged from the local viewer's match view, on a Host and a LAN Guest alike; the match
        // checks the Order again when it applies. With no view yet the match alone decides.
        MatchController? controller = Resolve(building, match);
        OrderRejection rejection = controller?.LastView is MatchView view && controller.Definitions is MatchDefinitions definitions
            ? RemovalCheck.Of(view, definitions, building!.Side, kind, building.Id)
            : OrderRejection.None;

        failureReason = OrderRejectionText.Format(kind, rejection, building);
        return rejection == OrderRejection.None;
    }

    private static MatchOrderKind KindOf(BuildingRemovalAction action) => action switch
    {
        BuildingRemovalAction.Deconstruct => MatchOrderKind.Deconstruct,
        BuildingRemovalAction.CancelDeconstruct => MatchOrderKind.CancelDeconstruct,
        BuildingRemovalAction.Demolish => MatchOrderKind.Demolish,
        _ => (MatchOrderKind)0,
    };

    private static bool IsPresent(Building? building, bool allowRemoteView = false) =>
        building != null && GodotObject.IsInstanceValid(building) && building.IsAlive
        && (allowRemoteView || !building.IsRemoteView);

    private static MatchController? Resolve(Building? building, MatchController? match) =>
        match ?? (building != null && GodotObject.IsInstanceValid(building) ? MatchController.FindFor(building) : null);
}
