using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Bot;

/// <summary>Keeps waste from stopping the factories in a Match mode with heaps: the Bot marks another before its HQ takes no more.</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>The heap to mark, when the HQ has little room left for waste and no heap in its circle takes the waste it holds most of; null otherwise.</summary>
    private static BuildingRecord? HeapDue(BotWorld w)
    {
        if (w.Match.Mode.Workshops == null || w.Match.Stores is not LocalStores stores || w.Hq is not BuildingState hq || stores.At(hq.Id)?.Depot is not GoodsStore depot)
        {
            return null;
        }

        int most = -1;
        for (int good = 0; good < stores.Goods.Count; good++)
        {
            most = depot.LimitOf(good) > 0 && (most < 0 || depot.Held(good) > depot.Held(most)) ? good : most;
        }

        if (most < 0 || depot.RoomFor(most) * 4 > depot.LimitOf(most) || stores.HasHeapFor(hq.Id, most))
        {
            return null;
        }

        BuildingRecord? heap = w.Match.Definitions.Buildings.FirstOrDefault(building => building.HeapRoom > 0 && w.Roster.Faction.CanPlace(building.Id));
        return heap != null && w.CountBuildings(heap.Id) < heap.MaxPerSide ? heap : null;
    }
}
