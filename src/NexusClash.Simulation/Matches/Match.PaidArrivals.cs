using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Paid arrivals (<see cref="ArrivalPriceRecord"/>): a building that brings Units takes a Good once in each
/// countdown and cuts what is left of it. It pays by itself as soon as its Side can, only while the
/// countdown runs, until its player turns that off with an Order.
/// </summary>
public sealed partial class Match
{
    private void PayForArrival(BuildingState building, ArrivalState arrivals, ArrivalRecord record)
    {
        if (record.Price is ArrivalPriceRecord price && arrivals is { PaysByItself: true, IsPaid: false }
            && Goods.TryCharge(building.Side, new GoodsContext(building.Id, building.Position), price.Cost.Good, price.Cost.Amount))
        {
            arrivals.Pay(record.Seconds, price.TimeCut);
        }
    }

    private OrderOutcome SubmitSetPaidArrivals(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection == OrderRejection.None && building != null)
        {
            rejection = SetPaidArrivals(building, order.Value != 0);
        }

        return rejection == OrderRejection.None
            ? new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1)
            : OrderOutcome.Refuse(tag, order.Kind, rejection);
    }

    private OrderRejection SetPaidArrivals(BuildingState building, bool pays)
    {
        if (building.Arrivals is not ArrivalState arrivals || Definitions.GetBuilding(building.Definition).Arrivals?.Price == null)
        {
            return OrderRejection.NoPaidArrivals;
        }

        if (!building.IsOperational)
        {
            return OrderRejection.NotOperational;
        }

        if (arrivals.PaysByItself == pays)
        {
            return OrderRejection.AlreadySet;
        }

        arrivals.PaysByItself = pays;
        return OrderRejection.None;
    }
}
