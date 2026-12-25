using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Production;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Turns paid arrivals off while the Stockpile is short of what they take, by the reserve in the Bot's plan, so that
/// the Good goes to other things first, and on again once there is twice as much.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    public void TickPaidArrivals(BotWorld w)
    {
        int reserve = w.Roster.Plan.ArrivalPriceReserve;
        foreach (BuildingState building in w.Buildings)
        {
            if (!building.IsOperational || building.Arrivals is not ArrivalState arrivals
                || w.Match.Definitions.GetBuilding(building.Definition).Arrivals?.Price is not ArrivalPriceRecord price)
            {
                continue;
            }

            int held = w.Stockpile[price.Cost.Good];
            bool isWanted = held >= (arrivals.PaysByItself ? reserve : reserve * 2);
            if (isWanted != arrivals.PaysByItself)
            {
                w.SetPaidArrivals(building, isWanted);
            }
        }
    }
}
