using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Construction;

namespace NexusClash.Systems.Bot;

/// <summary>
/// The Bot's base management, by the Orders a player has: it Deconstructs Resource Stations whose
/// Deposits have run out (it never Demolishes) and builds a second HQ once its economy is established.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    private readonly List<Building> _depletedStationsBuffer = new();

    /// <summary>
    /// Deconstructs each of the Side's Resource Stations and Station sites with no Deposit of its
    /// Raw resource left in range, getting part of its cost back; its Workers are then reassigned.
    /// </summary>
    public void DeconstructDepletedStations(MatchController controller, SideState side)
    {
        float range = controller.Config!.ResourceStationDepositRange;
        _depletedStationsBuffer.Clear();
        IReadOnlyList<Building> buildings = side.Buildings;
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b == null || !GodotObject.IsInstanceValid(b) || !b.IsAlive || b.IsDeconstructing)
            {
                continue;
            }

            if (!b.TryGetStationResourceType(out RawResourceType resource))
            {
                continue;
            }

            if (controller.CountDepositsInRange(BotQueries.GetWorldPosition(b), resource, range) > 0)
            {
                continue;
            }

            if (BuildingRemovalService.CanDeconstruct(b, controller, out _))
            {
                _depletedStationsBuffer.Add(b);
            }
        }

        // Deconstructing can free a building at once (a site with no progress), so act on a copy.
        for (int i = 0; i < _depletedStationsBuffer.Count; i++)
        {
            BuildingRemovalService.TryDeconstruct(_depletedStationsBuffer[i], controller, out _);
        }
    }

    /// <summary>
    /// With the opening done, a full Reserve and enough Workers, the economy is established: the
    /// Bot then puts its spare Wood and Ore into a second HQ before more factories. Returns true when
    /// the Bot is saving up for it, so nothing else spends the Stockpile this decision.
    /// </summary>
    private bool TickSecondHq(SideId controlledSide, MatchController controller, SideState side, bool hasFullReserve)
    {
        if (!hasFullReserve || !IsEconomyEstablished(controller, side))
        {
            return false;
        }

        if (controller.CountHqsAndSites(controlledSide) >= BuildingCatalog.GetMaxPerSide(BuildingType.HQ))
        {
            return false;
        }

        if (_placement.TryPlaceSecondHq(controlledSide, controller, side, side.HQ))
        {
            return true;
        }

        // Save up while it can't afford the HQ yet; a refused spot shouldn't stall the rest of the build.
        return !controller.Goods.CanAfford(side.Side, GoodsContext.SideWide, controller.Config!.GetBuildingCost(BuildingType.HQ));
    }

    private bool IsEconomyEstablished(MatchController controller, SideState side) =>
        _openingStage == BotOpeningStage.Complete
        && BotQueries.CountLiveRobots(side, RobotType.Worker) >= BotQueries.ResolveTuning(controller.Config).SecondHqMinWorkers;
}
