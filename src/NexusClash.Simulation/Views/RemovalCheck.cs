using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Views;

/// <summary>
/// Whether a viewer may give a removal order (Deconstruct, Cancel Deconstruct, Demolish) on a
/// building, judged from its <see cref="MatchView"/> alone: the reason the match would refuse it
/// with (<see cref="Match.CheckRemoval"/>), so a Host, a Guest and a Replay decide the same way
/// before asking to confirm. The match still checks the order itself when it applies.
/// </summary>
public static class RemovalCheck
{
    public static OrderRejection Of(MatchView view, MatchDefinitions definitions, SideId issuer, MatchOrderKind kind, EntityId building)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        System.ArgumentNullException.ThrowIfNull(definitions);
        if (!view.TryGetBuilding(building, out BuildingView shown))
        {
            return OrderRejection.InvalidTarget;
        }

        if (shown.Side != issuer)
        {
            return OrderRejection.NotOwned;
        }

        bool isHq = definitions.GetBuilding(shown.Definition).IsHq;
        bool underAttack = shown.Detail is { UnderAttackSeconds: > 0f };
        bool deconstructing = shown.IsDeconstructing == true;
        OrderRejection guests = view.SideOf(issuer)?.Offers?.KeptForGuests(building) ?? OrderRejection.None;
        return kind switch
        {
            MatchOrderKind.Deconstruct => deconstructing ? OrderRejection.AlreadyDeconstructing
                : underAttack ? OrderRejection.UnderAttack
                : shown.Conditions.HasFlag(BuildingConditionFlags.ClosedForTier) ? OrderRejection.HqIsClosed
                : isHq && !HasAnotherStandingHq(view, definitions, shown) ? OrderRejection.HqNeedsAnotherHq
                : guests,
            MatchOrderKind.CancelDeconstruct => deconstructing ? OrderRejection.None : OrderRejection.NotDeconstructing,
            MatchOrderKind.Demolish => isHq ? OrderRejection.CannotDemolishHq
                : underAttack ? OrderRejection.UnderAttack
                : guests,
            _ => OrderRejection.InvalidOrder,
        };
    }

    /// <summary>True when <paramref name="hq"/>'s Side has another finished HQ in the view that is not being Deconstructed.</summary>
    private static bool HasAnotherStandingHq(MatchView view, MatchDefinitions definitions, BuildingView hq)
    {
        foreach (BuildingView other in view.Buildings)
        {
            if (other.Id != hq.Id && other.Side == hq.Side && !other.IsRemembered
                && other.IsUnderConstruction == false && other.IsDeconstructing == false
                && definitions.GetBuilding(other.Definition).IsHq)
            {
                return true;
            }
        }

        return false;
    }
}
