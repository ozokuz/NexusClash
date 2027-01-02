using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Where haulers bring Goods only within the circle of an HQ or a Depot, somebody has to carry them to the Construction sites beyond, or their builders wait there for good.</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>True while one more Construction site would only take Goods and hands from those there are (<see cref="BotTuningRecord.SitesAtOnce"/>).</summary>
    private static bool HasSitesEnough(BotWorld w) => w.Match.Stores != null && w.Buildings.Count(building => building.IsAlive && building.IsUnderConstruction && !w.IsBuiltByCrew(building)) >= w.Tuning.SitesAtOnce;

    /// <summary>True while a builder has something to do at <paramref name="site"/>: Goods it can work with lie there, or it is a site that nobody but it brings any to.</summary>
    private static bool IsReadyToBuild(BotWorld w, BuildingState site) => w.Match.HasGoodsToBuild(site) || w.Match.Stores?.CircleOf(site.Id) == null;

    /// <summary>True when all that <paramref name="site"/> costs lies there: it needs a builder and nothing else.</summary>
    private static bool HasAllItCosts(BotWorld w, BuildingState site) =>
        w.Match.Stores is LocalStores stores && w.Match.Definitions.GetBuilding(site.Definition).Cost.All(cost => stores.SiteLacks(site.Id, cost.Good) == 0);

    /// <summary>
    /// The nearest builder that waits at another site for Goods, for a <paramref name="site"/> that only needs one. A colony whose builders all wait, and whose other Workers stay free to haul,
    /// would else build nothing more.
    /// </summary>
    private static UnitState? WaitingBuilderFor(BotWorld w, BuildingState site) => !HasAllItCosts(w, site) ? null
        : w.Units.Where(unit => unit is { IsAlive: true, Hurt: null, Gathering: not null, Builder.Phase: not BuilderPhase.Idle } && !w.IsAbroad(unit.Id)
                && w.Building(unit.Builder.ConstructionSite) is { IsAlive: true, IsUnderConstruction: true } at && !w.Match.HasGoodsToBuild(at))
            .MinBy(unit => BotWorld.HorizontalSqrDistance(unit.Position, site.Position));

    /// <summary>
    /// Calls builders that wait for Goods away while the HQ has fewer haulers than it wants: were all of them to stand at the sites, nobody would bring what they wait for. They join
    /// the idle ones, of whom haulers are taken first.
    /// </summary>
    private void CallWaitingBuildersAway(BotWorld w)
    {
        if (w.Match.Stores is not LocalStores stores || w.Hq is not BuildingState hq || stores.At(hq.Id) is not { } hub)
        {
            return;
        }

        int missing = hub.Haulers - _idleWorkersBuffer.Count;
        for (int i = 0; i < _constructionSitesBuffer.Count; i++)
        {
            ConstructionSiteEntry entry = _constructionSitesBuffer[i];
            if (entry.BuilderCount == 0 || w.Match.HasGoodsToBuild(entry.Site))
            {
                continue;
            }

            // Where nobody hauls one stays, to go on with what is carried there. A second one is only in the way.
            int most = IsReadyToBuild(w, entry.Site) ? entry.BuilderCount - 1 : missing;
            foreach (UnitState builder in w.Units)
            {
                if (most > 0 && !w.IsAbroad(builder.Id) && builder is { IsAlive: true, Gathering: not null, Builder.Phase: not BuilderPhase.Idle } && builder.Builder.ConstructionSite == entry.Site.Id
                    && w.Move(builder.Id, builder.Position, 0.5f).Applied)
                {
                    _idleWorkersBuffer.Add(builder);
                    entry.BuilderCount--;
                    most--;
                    missing--;
                }
            }

            _constructionSitesBuffer[i] = entry;
        }
    }

    /// <summary>True while <paramref name="unit"/> carries Goods to a Construction site, which it goes on with until that has all.</summary>
    private static bool IsSupplyingSite(BotWorld w, UnitState unit) =>
        w.Match.Stores?.AskOf(unit.Id) is CarryAsk ask && w.Building(ask.To) is { IsAlive: true, IsUnderConstruction: true };

    /// <summary>One for each site that waits, or two while haulers have nothing to do: an Idle Worker, a hauler that waits, or else the last of those who stand there and can't build.</summary>
    private void SendWorkersToFarSites(BotWorld w)
    {
        if (w.Match.Stores is not LocalStores stores)
        {
            return;
        }

        // What haulers can supply gets built first: the more stands near the HQ, the fewer hands are missed there. Only hunger and a Station, which brings in what all others need,
        // don't wait for that.
        bool isNearFirst = _constructionSitesBuffer.Exists(entry => stores.HaulersCanSupply(entry.Site.Id) && !HasAllItCosts(w, entry.Site));
        bool isHungry = IsShortOfFood(w);
        foreach (BuildingState site in _constructionSitesBuffer.Select(entry => entry.Site))
        {
            bool isMeals = isHungry && IsForFood(w, site);
            if ((isNearFirst && !isMeals && w.StationGoodOf(site) == null) || !stores.SiteWaitsForHands(site.Id) || w.Units.Count(unit => stores.AskOf(unit.Id)?.To == site.Id) is var carriers && carriers >= w.Tuning.BillCarriers)
            {
                continue;
            }

            UnitState? carrier = _idleWorkersBuffer.Find(worker => worker.Gathering is { HasCargo: false }) ?? _haulersBuffer.Find(hauler => hauler.Gathering is { HasCargo: false } && stores.HaulOf(hauler.Id) == null);
            if (carrier == null && carriers > 0)
            {
                // A second one goes only when nobody misses it.
                continue;
            }

            carrier ??= w.Units.LastOrDefault(unit => unit is { IsAlive: true, Gathering.HasCargo: false, Builder.Phase: BuilderPhase.Building } && !w.IsAbroad(unit.Id) && unit.Builder.ConstructionSite == site.Id)
                ?? (isMeals ? _gatheringWorkersBuffer.Find(worker => worker.Gathering is { HasCargo: false }) : null);
            if (carrier != null && w.Submit(MatchOrder.Carry(w.Side, [carrier.Id], site.Id)).Applied)
            {
                _idleWorkersBuffer.Remove(carrier);
                _gatheringWorkersBuffer.Remove(carrier);
                _haulersBuffer.Remove(carrier);
            }
        }
    }

    /// <summary>True while <paramref name="unit"/> empties the Out-tray of a far building, which it goes on with until nothing is left there.</summary>
    private static bool IsEmptyingTray(BotWorld w, UnitState unit) => w.Match.Stores?.AskOf(unit.Id) is { From.IsNone: false } ask && ask.To == w.Hq?.Id;

    /// <summary>
    /// Has what lies in the Out-trays of buildings outside every circle brought to the HQ: no hauler ever goes there, so a far Station would fill up once and then stand still. An idle
    /// Worker goes, or one of those who gather for it, who have nothing to do once it is full. Carried there on an Order, Goods may take all the room, so there is an end once the HQ has enough of them. When the HQ has none of it, anybody who gathers goes, for however little, and while it has few, somebody goes for one load.
    /// </summary>
    private void EmptyFarTrays(BotWorld w)
    {
        if (w.Match.Stores is not LocalStores stores || w.Hq is not BuildingState hq)
        {
            return;
        }

        foreach (BuildingState building in w.Buildings)
        {
            if (!building.IsOperational || stores.At(building.Id)?.OutTray == null || stores.CircleOf(building.Id) != null)
            {
                continue;
            }

            int carriers = w.Units.Count(unit => stores.AskOf(unit.Id) is CarryAsk ask && ask.From == building.Id);
            foreach (DefinitionId good in stores.Goods)
            {
                int lies = stores.FetchableAt(building.Id, good);
                int load = stores.Rules.HandLoad;
                int has = stores.UsableIn(hq.Id, good);
                bool isOut = has == 0;
                int worthIt = carriers > 0 || has >= 2 * load ? 2 * (carriers + 1) * load : isOut ? 1 : load;
                if (carriers >= w.Tuning.BillCarriers || lies < worthIt || stores.RoomAt(hq.Id, good) <= 0 || has >= 2 * NeededOf(w, good))
                {
                    continue;
                }

                UnitState? carrier = _idleWorkersBuffer.Find(worker => worker.Gathering is { HasCargo: false })
                    ?? _gatheringWorkersBuffer.Find(worker => worker.Gathering is { HasCargo: false } job && job.Station == building.Id)
                    ?? (carriers == 0 && isOut ? _gatheringWorkersBuffer.Find(worker => worker.Gathering is { HasCargo: false }) : null);
                if (carrier != null && w.Submit(MatchOrder.Carry(w.Side, [carrier.Id], hq.Id, building.Id, good)).Applied)
                {
                    _idleWorkersBuffer.Remove(carrier);
                    _gatheringWorkersBuffer.Remove(carrier);
                    carriers++;
                }
            }
        }
    }
}
