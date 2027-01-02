using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>A factory outside every circle, such as one on a vent, gets what it takes from Workers who are sent with it: no hauler ever goes there.</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>True while <paramref name="unit"/> brings a far factory what it takes, which it goes on with until the In-tray is full.</summary>
    private static bool IsSupplyingFactory(BotWorld w, UnitState unit) =>
        w.Match.Stores?.AskOf(unit.Id) is CarryAsk ask && w.Building(ask.To) is { IsOperational: true, AutomaticFactory: not null };

    /// <summary>Sends one Worker to each far factory that has room for a full load of something the HQ has, as long as what it makes is wanted.</summary>
    private void SupplyFarFactories(BotWorld w)
    {
        if (w.Match.Stores is not LocalStores stores || w.Hq is not BuildingState hq)
        {
            return;
        }

        foreach (BuildingState building in w.Buildings)
        {
            if (!building.IsOperational || w.Match.ActiveRecipeOf(building) is not FactoryRecipeRecord recipe || stores.CircleOf(building.Id) != null || NeedsNoCrew(w, recipe.MainGood, w.Stockpile)
                || w.Units.Any(unit => stores.AskOf(unit.Id)?.To == building.Id)
                || !recipe.Inputs.Any(input => stores.RoomAt(building.Id, input.Good) >= stores.Rules.HandLoad && stores.UsableIn(hq.Id, input.Good) > 0))
            {
                continue;
            }

            UnitState? carrier = _idleWorkersBuffer.Find(worker => worker.Gathering is { HasCargo: false })
                ?? _haulersBuffer.Find(hauler => hauler.Gathering is { HasCargo: false } && stores.HaulOf(hauler.Id) == null)
                ?? _gatheringWorkersBuffer.Find(worker => worker.Gathering is { HasCargo: false });
            if (carrier != null && w.Submit(MatchOrder.Carry(w.Side, [carrier.Id], building.Id)).Applied)
            {
                _idleWorkersBuffer.Remove(carrier);
                _haulersBuffer.Remove(carrier);
                _gatheringWorkersBuffer.Remove(carrier);
            }
        }
    }
}
