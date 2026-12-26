using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Buildings made Bigger in a Match mode that says how (<see cref="BiggerRecord"/>): once for each factory or Station, which is closed for a
/// while and then takes in and puts out more for each batch or load. Its owner, its crew and its recipe may change meanwhile.
/// </summary>
public sealed partial class Match
{
    private OrderOutcome SubmitMakeBigger(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection == OrderRejection.None)
        {
            rejection = MakeBigger(building!);
        }

        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    private OrderRejection MakeBigger(BuildingState building)
    {
        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        if (Mode.Economy?.Bigger is not BiggerRecord rule || !record.CanBeBigger)
        {
            return OrderRejection.CannotBeBigger;
        }

        if (building.Works.IsEnlarged)
        {
            return OrderRejection.AlreadyBigger;
        }

        if (!building.IsOperational || building.Works.IsClosed)
        {
            return OrderRejection.NotOperational;
        }

        GoodAmounts cost = rule.GoodsFor(record);
        GoodsContext at = new(building.Id, building.Position);
        if (!Goods.Available(building.Side, at).Covers(cost))
        {
            return OrderRejection.NotAffordable;
        }

        OrderRejection payment = Pay(building.Side, Economy.Credits.Of(rule.Credits), cost);
        if (payment != OrderRejection.None)
        {
            return payment;
        }

        ChargeForBuilding(building.Side, at, cost);
        NoteBuiltIn(building.Side, building.Id, cost);
        CloseFor(building, works => works.Enlarge(rule.Seconds));
        return OrderRejection.None;
    }

    /// <summary>Stops everything in <paramref name="building"/> for what <paramref name="work"/> does to it.</summary>
    private static void CloseFor(BuildingState building, System.Action<WorksState> work)
    {
        building.StopCrank();
        building.AutomaticFactory?.Close();
        work(building.Works);
    }

    /// <summary>One tick of what <paramref name="building"/> is closed for, which waits while it is being taken down.</summary>
    private void TickClosed(BuildingState building)
    {
        if (building.Works.IsClosed && building.IsOperational && (!building.Works.IsAboutToOpen || TryUnfold(building)))
        {
            building.Works.Tick();
            if (!building.Works.IsClosed)
            {
                building.AutomaticFactory?.SetBlock(Production.ProductionBlock.None, default);
            }
        }
    }

    /// <summary>What the input and output of <paramref name="building"/> are multiplied by: 1 unless it is a Bigger one that has opened again.</summary>
    internal int TimesOf(BuildingState building) => building.Works.IsBigger ? Mode.Economy?.Bigger?.Times ?? 1 : 1;

    private GoodAmounts PaidToEnlarge(BuildingState building) =>
        building.Works.IsEnlarged && Mode.Economy?.Bigger is BiggerRecord rule ? rule.GoodsFor(Definitions.GetBuilding(building.Definition)) : default;
}
