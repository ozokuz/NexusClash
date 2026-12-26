using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// The Bot's base management, by the Orders a player has: it Deconstructs Resource Stations whose
/// Deposits have run out (it never Demolishes) and builds a second HQ once its economy is established.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    private readonly List<BuildingState> _depletedStationsBuffer = new();

    /// <summary>
    /// Deconstructs each of the Side's Resource Stations and Station sites with no Deposit of its
    /// Raw resource left in range, getting part of its cost back; its Workers are then reassigned.
    /// </summary>
    public void DeconstructDepletedStations(BotWorld w)
    {
        float range = w.Rules.ResourceStationDepositRange;
        _depletedStationsBuffer.Clear();
        foreach (BuildingState b in w.Buildings)
        {
            if (!b.IsAlive || b.IsDeconstructing || w.StationGoodOf(b) is not DefinitionId good)
            {
                continue;
            }

            if (w.CountDepositsInRange(b.Position, good, range) > 0)
            {
                continue;
            }

            if (w.Match.CheckRemoval(w.Side, MatchOrderKind.Deconstruct, b.Id) == OrderRejection.None)
            {
                _depletedStationsBuffer.Add(b);
            }
        }

        // Deconstructing can free a building at once (a site with no progress), so act on a copy.
        foreach (BuildingState station in _depletedStationsBuffer)
        {
            w.Deconstruct(station);
        }
    }

    /// <summary>
    /// With the opening done, a full Reserve and enough Workers, the economy is established: the
    /// Bot then puts its spare Goods into a second HQ before more factories. Returns true when
    /// the Bot is saving up for it, so nothing else spends the Stockpile this decision.
    /// </summary>
    private bool TickSecondHq(BotWorld w, bool hasFullReserve)
    {
        if (!hasFullReserve || !IsEconomyEstablished(w) || w.Roster.PlaceableHq is not BuildingRecord hq || !w.MayPlace(hq.Id))
        {
            return false;
        }

        // Without a limit on HQs the Bot still wants only a second one.
        int maxHqs = hq.MaxPerSide > 0 ? hq.MaxPerSide : 2;
        if (w.CountHqsAndSites() >= maxHqs)
        {
            return false;
        }

        if (_placement.TryPlaceSecondHq(w, hq.Id, w.Hq))
        {
            return true;
        }

        // Save up while it can't afford the HQ yet; a refused spot shouldn't stall the rest of the build.
        return !w.CanAfford(hq.Cost);
    }

    private bool IsEconomyEstablished(BotWorld w) =>
        IsOpeningComplete
        && w.CountLiveUnits(IsWorker) >= w.Tuning.SecondHqMinWorkers;
}
