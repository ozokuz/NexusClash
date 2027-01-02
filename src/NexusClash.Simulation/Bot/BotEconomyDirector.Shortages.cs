using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Where Goods lie in stores, a colony of few hands that gathers a little of everything waits for minutes until it can finish a site. So what a Construction site waits for is gathered first.</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>The Station for the Good that Construction sites lack most of and that isn't in store either, or that food is made of while there is little to eat; -1 while there is none.</summary>
    private int _shortOf = -1;

    /// <summary>How many gather what the sites wait for before anybody waits for something to haul.</summary>
    private const int LeastForShortage = 2;

    private void FindShortage(BotWorld w)
    {
        _shortOf = -1;
        bool isHungry = IsShortOfFood(w);
        if (w.Match.Stores is not LocalStores stores || (isHungry && _foodChain.Count == 0))
        {
            return;
        }

        int worst = 0;
        for (int i = 0; i < _stations.Count; i++)
        {
            DefinitionId good = w.Roster.StationGoods[i];
            int missing = _stations[i] == null ? 0 : _constructionSitesBuffer.Sum(entry => stores.SiteLacks(entry.Site.Id, good)) - w.Stockpile[good];
            if (isHungry && _stations[i] != null && _foodChain.Contains(good))
            {
                missing = SimMath.Max(missing, w.Tuning.SupplyStock - w.Stockpile[good]);
            }

            if (missing > worst)
            {
                (_shortOf, worst) = (i, missing);
            }
        }
    }

    /// <summary>Moves one who gathers what there is plenty of to the Station that sites wait for. While hardly any of it is left nobody can haul it, so then one of those kept for that goes.</summary>
    private void SendGathererToShortage(BotWorld w)
    {
        if (_shortOf < 0 || _stations[_shortOf] is not BuildingState station)
        {
            return;
        }

        UnitState? mover = _gatheringWorkersBuffer.Find(unit => unit is { IsAlive: true, Gathering: { HasCargo: false } job } && w.Building(job.Station) is BuildingState at
            && w.Roster.StationIndexOf(w.StationGoodOf(at)) is >= 0 and int from && from != _shortOf && !FeedsTheHungry(w, from)
            && w.Stockpile[w.Roster.StationGoods[from]] >= 2 * w.Tuning.SupplyStock && Gathers(w, unit, _shortOf));
        if (mover == null && _staff[_shortOf] < LeastForShortage && w.Stockpile[w.Roster.StationGoods[_shortOf]] < w.Match.Stores!.Rules.HandLoad)
        {
            mover = _haulersBuffer.Find(unit => unit is { IsAlive: true, CanWork: true, Gathering.HasCargo: false } && w.Match.Stores.HaulOf(unit.Id) == null && Gathers(w, unit, _shortOf));
        }

        if (mover != null && w.ForUnit(MatchOrderKind.AssignWorker, mover.Id, station.Id).Applied)
        {
            _gatheringWorkersBuffer.Remove(mover);
            _haulersBuffer.Remove(mover);
            _staff[_shortOf]++;
        }
    }
}
