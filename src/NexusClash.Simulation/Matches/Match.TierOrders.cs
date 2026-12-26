using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tiers;

namespace NexusClash.Simulation.Matches;

/// <summary>The Orders of a Match mode with Tiers: to put a Bill on the main HQ or that of a colony, to take it off again, and what to pay a line of it with.</summary>
public sealed partial class Match
{
    private OrderOutcome SubmitTierOrder(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = CheckTierOrder(issuer, order, out SideTier? state, out int choice);
        if (rejection != OrderRejection.None || state == null)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection);
        }

        switch (order.Kind)
        {
            case MatchOrderKind.StartUpgrade:
                state.IsUpgrading = true;
                SizeBill(issuer, state);
                break;
            case MatchOrderKind.CancelUpgrade:
                DropFirstCall(_buildingsById[state.Hq]);
                CancelUpgradeOf(state);
                SizeBill(issuer, state);
                break;
            default:
                state.Choose(order.Value, choice);
                SizeBill(issuer, state);
                break;
        }

        return new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1);
    }

    private OrderRejection CheckTierOrder(SideId issuer, MatchOrder order, out SideTier? state, out int choice)
    {
        choice = 0;
        state = null;
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? hq);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        state = GrowthAt(hq!);
        if (state == null)
        {
            return OrderRejection.NotTheMainHq;
        }

        if (NextTierOf(issuer, state) is not TierRecord next)
        {
            return OrderRejection.HighestTier;
        }

        if (state.IsClosed)
        {
            return OrderRejection.HqIsClosed;
        }

        switch (order.Kind)
        {
            case MatchOrderKind.StartUpgrade:
                return state.IsUpgrading ? OrderRejection.AlreadyUpgrading : !hq!.IsStanding ? OrderRejection.NotOperational : OrderRejection.None;
            case MatchOrderKind.CancelUpgrade:
                return state.IsUpgrading ? OrderRejection.None : OrderRejection.NotUpgrading;
            default:
                if (order.Value < 0 || order.Value >= next.Bill.Count || order.Definition is not DefinitionId good || next.Bill[order.Value].ChoiceOf(good) is not (>= 0 and int chosen))
                {
                    return OrderRejection.NotOnTheBill;
                }

                choice = chosen;
                return state.ChoiceOf(order.Value) == chosen ? OrderRejection.AlreadySet : OrderRejection.None;
        }
    }
}
