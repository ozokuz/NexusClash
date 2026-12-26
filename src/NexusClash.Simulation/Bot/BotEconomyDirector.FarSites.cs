using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Where haulers bring Goods only within the circle of an HQ or a Depot, somebody has to carry them to the Construction sites beyond, or their builders wait there for good.</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>True while <paramref name="unit"/> carries Goods to a Construction site, which it goes on with until that has all.</summary>
    private static bool IsSupplyingSite(BotWorld w, UnitState unit) =>
        w.Match.Stores?.AskOf(unit.Id) is CarryAsk ask && w.Building(ask.To) is { IsAlive: true, IsUnderConstruction: true };

    /// <summary>One for each site that waits: an Idle Worker, or else the last of those who stand there and can't build.</summary>
    private void SendWorkersToFarSites(BotWorld w)
    {
        // What haulers can supply gets built first: the more stands near the HQ, the fewer hands are missed there.
        if (w.Match.Stores is not LocalStores stores || _constructionSitesBuffer.Exists(entry => stores.HaulersCanSupply(entry.Site.Id)))
        {
            return;
        }

        foreach (BuildingState site in _constructionSitesBuffer.Select(entry => entry.Site))
        {
            if (!stores.SiteWaitsForHands(site.Id) || w.Units.Any(unit => stores.AskOf(unit.Id)?.To == site.Id))
            {
                continue;
            }

            UnitState? carrier = _idleWorkersBuffer.Find(worker => worker.Gathering is { HasCargo: false })
                ?? w.Units.LastOrDefault(unit => unit is { IsAlive: true, Gathering.HasCargo: false, Builder.Phase: BuilderPhase.Building } && unit.Builder.ConstructionSite == site.Id);
            if (carrier != null && w.Submit(MatchOrder.Carry(w.Side, [carrier.Id], site.Id)).Applied)
            {
                _idleWorkersBuffer.Remove(carrier);
            }
        }
    }
}
