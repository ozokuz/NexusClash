using System;
using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Bot;

/// <summary>Drives opening build order, bottleneck factory expansion, Worker staffing, and Robot Factory queueing for the Bot.</summary>
internal sealed partial class BotEconomyDirector
{
    private struct ConstructionSiteEntry
    {
        public BuildingState Site;
        public int BuilderCount;
    }

    private readonly BotPlacementPlanner _placement;
    private readonly List<RobotState> _idleWorkersBuffer = new();
    private readonly List<RobotState> _gatheringWorkersBuffer = new();
    private readonly List<ConstructionSiteEntry> _constructionSitesBuffer = new();

    public BotEconomyDirector(BotPlacementPlanner placementPlanner)
    {
        _placement = placementPlanner;
    }

    public BotOpeningStage OpeningStage { get; private set; } = BotOpeningStage.WoodStation;

    public void Reset()
    {
        OpeningStage = BotOpeningStage.WoodStation;
    }

    public void TickEconomyAndConstruction(BotWorld w, bool hasFullReserve)
    {
        BotTuningRecord tuning = w.Tuning;
        GoodAmounts stockpile = w.Stockpile;
        BuildingState? ownHq = w.Hq;

        if (!w.HasActiveOrBuildingStationServingDeposits(BotDefinitions.WoodStation, BotDefinitions.Wood))
        {
            OpeningStage = BotOpeningStage.WoodStation;
            _placement.TryPlaceResourceStation(w, BotDefinitions.WoodStation, BotDefinitions.Wood);
            return;
        }

        if (!w.HasActiveOrBuildingStationServingDeposits(BotDefinitions.OreStation, BotDefinitions.Ore))
        {
            OpeningStage = BotOpeningStage.OreStation;
            _placement.TryPlaceResourceStation(w, BotDefinitions.OreStation, BotDefinitions.Ore);
            return;
        }

        if (w.CountBuildings(BotDefinitions.MetalFactory) == 0)
        {
            OpeningStage = BotOpeningStage.MetalFactory;
            _placement.TryPlaceNearHq(w, BotDefinitions.MetalFactory, ownHq);
            return;
        }

        if (!w.HasActiveOrBuildingStationServingDeposits(BotDefinitions.CrystalStation, BotDefinitions.Crystal))
        {
            OpeningStage = BotOpeningStage.CrystalStation;
            _placement.TryPlaceResourceStation(w, BotDefinitions.CrystalStation, BotDefinitions.Crystal);
            return;
        }

        if (w.CountBuildings(BotDefinitions.RobotFactory) == 0)
        {
            OpeningStage = BotOpeningStage.RobotFactory;
            _placement.TryPlaceNearHq(w, BotDefinitions.RobotFactory, ownHq);
            return;
        }

        if (w.CountBuildings(BotDefinitions.MunitionsFactory) == 0)
        {
            OpeningStage = BotOpeningStage.MunitionsFactory;
            _placement.TryPlaceNearHq(w, BotDefinitions.MunitionsFactory, ownHq);
            return;
        }

        OpeningStage = BotOpeningStage.Complete;

        if (TickSecondHq(w, hasFullReserve))
        {
            return;
        }

        GoodAmounts combatCost = w.CombatRobotRecord.BuildCost;
        int metalFactories = w.CountBuildings(BotDefinitions.MetalFactory);
        if (metalFactories < tuning.MaxMetalFactories
            && stockpile[BotDefinitions.Metal] < combatCost[BotDefinitions.Metal] * tuning.SecondRobotFactoryCostMultiplier
            && w.CanAfford(w.BuildingCost(BotDefinitions.MetalFactory))
            && stockpile[BotDefinitions.Wood] >= tuning.SecondMetalFactoryWoodThreshold
            && stockpile[BotDefinitions.Ore] >= tuning.SecondMetalFactoryOreThreshold)
        {
            if (_placement.TryPlaceNearHq(w, BotDefinitions.MetalFactory, ownHq))
            {
                return;
            }
        }

        int munitionsFactories = w.CountBuildings(BotDefinitions.MunitionsFactory);
        if (munitionsFactories < tuning.MaxMunitionsFactories
            && stockpile[BotDefinitions.Ammo] < (w.CombatRobotRecord.Weapon?.Magazine?.Capacity ?? 0)
            && stockpile[BotDefinitions.Metal] >= tuning.SecondMunitionsFactoryMetalThreshold
            && w.CanAfford(w.BuildingCost(BotDefinitions.MunitionsFactory))
            && stockpile[BotDefinitions.Wood] >= tuning.SecondMunitionsFactoryWoodThreshold
            && stockpile[BotDefinitions.Ore] >= tuning.SecondMunitionsFactoryOreThreshold)
        {
            if (_placement.TryPlaceNearHq(w, BotDefinitions.MunitionsFactory, ownHq))
            {
                return;
            }
        }

        int robotFactories = w.CountBuildings(BotDefinitions.RobotFactory);
        if (robotFactories < tuning.MaxRobotFactories
            && stockpile[BotDefinitions.Metal] >= combatCost[BotDefinitions.Metal] * tuning.SecondRobotFactoryCostMultiplier
            && stockpile[BotDefinitions.Crystal] >= combatCost[BotDefinitions.Crystal] * tuning.SecondRobotFactoryCostMultiplier
            && w.CanAfford(w.BuildingCost(BotDefinitions.RobotFactory)))
        {
            _placement.TryPlaceNearHq(w, BotDefinitions.RobotFactory, ownHq);
        }
    }

    public void TickWorkers(BotWorld w)
    {
        BotTuningRecord tuning = w.Tuning;
        BuildingState? woodStation = w.FindBestOperationalStationWithDeposits(BotDefinitions.WoodStation, BotDefinitions.Wood);
        BuildingState? oreStation = w.FindBestOperationalStationWithDeposits(BotDefinitions.OreStation, BotDefinitions.Ore);
        BuildingState? crystalStation = w.FindBestOperationalStationWithDeposits(BotDefinitions.CrystalStation, BotDefinitions.Crystal);

        _constructionSitesBuffer.Clear();
        foreach (BuildingState b in w.Buildings)
        {
            if (b.IsAlive && b.IsUnderConstruction)
            {
                _constructionSitesBuffer.Add(new ConstructionSiteEntry { Site = b, BuilderCount = 0 });
            }
        }

        int woodCount = 0;
        int oreCount = 0;
        int crystalCount = 0;
        _idleWorkersBuffer.Clear();
        _gatheringWorkersBuffer.Clear();

        foreach (RobotState robot in w.Robots)
        {
            if (!robot.IsAlive || (robot.Gathering == null && robot.Builder == null))
            {
                continue;
            }

            if (_placement.IsActiveStationScout(w, robot.Id))
            {
                continue;
            }

            BuildingState? assignedSite = w.Building(robot.Builder?.ConstructionSite ?? EntityId.None);
            bool activelyBuilding = robot.Builder is { Phase: not BuilderPhase.Idle }
                && assignedSite != null
                && assignedSite.IsAlive
                && assignedSite.IsUnderConstruction;

            if (activelyBuilding)
            {
                for (int s = 0; s < _constructionSitesBuffer.Count; s++)
                {
                    if (_constructionSitesBuffer[s].Site == assignedSite)
                    {
                        ConstructionSiteEntry entry = _constructionSitesBuffer[s];
                        entry.BuilderCount++;
                        _constructionSitesBuffer[s] = entry;
                        break;
                    }
                }

                continue;
            }

            BuildingState? assigned = w.Building(robot.Gathering?.Station ?? EntityId.None);
            bool activelyWorking = robot.Gathering is { Phase: not GatheringPhase.Idle } && assigned != null && assigned.IsOperational;
            if (!activelyWorking)
            {
                _idleWorkersBuffer.Add(robot);
                continue;
            }

            _gatheringWorkersBuffer.Add(robot);
            IncrementStationCount(assigned!.Definition, ref woodCount, ref oreCount, ref crystalCount);
        }

        if (_constructionSitesBuffer.Count > 0)
        {
            AssignIdleWorkersToSites(w, maxPerSite: 1);

            bool hasAnyOperationalStation = woodStation != null || oreStation != null || crystalStation != null;
            if (!hasAnyOperationalStation && _idleWorkersBuffer.Count > 0)
            {
                AssignIdleWorkersToSites(w, maxPerSite: 2);
            }

            for (int s = 0; s < _constructionSitesBuffer.Count; s++)
            {
                ConstructionSiteEntry entry = _constructionSitesBuffer[s];
                if (entry.BuilderCount > 0)
                {
                    continue;
                }

                RobotState? donor = PickGatheringDonorForSite(w, entry.Site, w.Stockpile, woodCount, oreCount, crystalCount, tuning.MinDonorStationWorkers);
                if (donor != null && w.ForRobot(MatchOrderKind.Build, donor.Id, entry.Site.Id).Applied)
                {
                    entry.BuilderCount++;
                    _constructionSitesBuffer[s] = entry;
                    _gatheringWorkersBuffer.Remove(donor);
                }
            }
        }

        foreach (RobotState worker in _idleWorkersBuffer)
        {
            if (worker.Gathering is not GatheringState job)
            {
                continue;
            }

            if (job.HasCargo && job.CargoType is DefinitionId cargo)
            {
                BuildingState? cargoStation = w.FindOperationalStationByResource(cargo);
                if (cargoStation != null && w.ForRobot(MatchOrderKind.AssignWorker, worker.Id, cargoStation.Id).Applied)
                {
                    IncrementStationCount(cargoStation.Definition, ref woodCount, ref oreCount, ref crystalCount);
                    continue;
                }
            }

            BuildingState? chosenStation = PickStationNeedingWorker(
                woodStation, oreStation, crystalStation, woodCount, oreCount, crystalCount, w.Stockpile);

            if (chosenStation != null && w.ForRobot(MatchOrderKind.AssignWorker, worker.Id, chosenStation.Id).Applied)
            {
                IncrementStationCount(chosenStation.Definition, ref woodCount, ref oreCount, ref crystalCount);
            }
        }

        int minDonor = tuning.MinDonorStationWorkers;
        RebalanceIfStationStarved(w, crystalStation, ref crystalCount, woodStation, ref woodCount, oreStation, ref oreCount, minDonor);
        RebalanceIfStationStarved(w, oreStation, ref oreCount, woodStation, ref woodCount, crystalStation, ref crystalCount, minDonor);
        RebalanceIfStationStarved(w, woodStation, ref woodCount, oreStation, ref oreCount, crystalStation, ref crystalCount, minDonor);
    }

    public void TickRobotProduction(BotWorld w, bool hasFullReserve)
    {
        BotTuningRecord tuning = w.Tuning;
        if (w.Match.RobotCountOf(w.Side) >= w.Match.FactionOf(w.Side).RobotCap)
        {
            return;
        }

        int totalWorkers = w.CountLiveRobots(BotDefinitions.Worker) + w.CountQueuedOrBuildingRobots(BotDefinitions.Worker);

        int activeStationTypes = 0;
        if (w.FindBestOperationalStationWithDeposits(BotDefinitions.WoodStation, BotDefinitions.Wood) != null)
        {
            activeStationTypes++;
        }

        if (w.FindBestOperationalStationWithDeposits(BotDefinitions.OreStation, BotDefinitions.Ore) != null)
        {
            activeStationTypes++;
        }

        if (w.FindBestOperationalStationWithDeposits(BotDefinitions.CrystalStation, BotDefinitions.Crystal) != null)
        {
            activeStationTypes++;
        }

        int desiredWorkers = OpeningStage == BotOpeningStage.Complete && hasFullReserve
            ? SimMath.Max(tuning.PostOpeningDesiredWorkersMin, activeStationTypes * 2)
            : SimMath.Max(tuning.OpeningDesiredWorkersMin, activeStationTypes);
        desiredWorkers = SimMath.Min(desiredWorkers, tuning.MaxDesiredWorkers);

        foreach (BuildingState b in w.Buildings)
        {
            if (!b.IsOperational || b.RobotFactory is not RobotFactoryState factory)
            {
                continue;
            }

            if (factory.HasActiveBuild || factory.Waiting.Count > 0)
            {
                continue;
            }

            DefinitionId nextType = totalWorkers < desiredWorkers ? BotDefinitions.Worker : BotDefinitions.CombatRobot;
            if (w.EnqueueRobot(b, nextType).Applied && nextType == BotDefinitions.Worker)
            {
                totalWorkers++;
            }
        }
    }

    private void AssignIdleWorkersToSites(BotWorld w, int maxPerSite)
    {
        for (int s = 0; s < _constructionSitesBuffer.Count && _idleWorkersBuffer.Count > 0; s++)
        {
            ConstructionSiteEntry entry = _constructionSitesBuffer[s];
            while (entry.BuilderCount < maxPerSite && _idleWorkersBuffer.Count > 0)
            {
                int bestIdx = -1;
                float bestSqr = float.MaxValue;
                for (int i = 0; i < _idleWorkersBuffer.Count; i++)
                {
                    if (_idleWorkersBuffer[i].Builder == null)
                    {
                        continue;
                    }

                    float sqr = BotWorld.HorizontalSqrDistance(_idleWorkersBuffer[i].Position, entry.Site.Position);
                    if (sqr < bestSqr)
                    {
                        bestSqr = sqr;
                        bestIdx = i;
                    }
                }

                if (bestIdx < 0)
                {
                    break;
                }

                RobotState candidate = _idleWorkersBuffer[bestIdx];
                if (w.ForRobot(MatchOrderKind.Build, candidate.Id, entry.Site.Id).Applied)
                {
                    entry.BuilderCount++;
                    _constructionSitesBuffer[s] = entry;
                    _idleWorkersBuffer.RemoveAt(bestIdx);
                }
                else
                {
                    break;
                }
            }
        }
    }

    private RobotState? PickGatheringDonorForSite(
        BotWorld w, BuildingState site, GoodAmounts stockpile, int woodCount, int oreCount, int crystalCount, int minDonorWorkers)
    {
        RobotState? best = null;
        float bestScore = float.MaxValue;

        foreach (RobotState candidate in _gatheringWorkersBuffer)
        {
            if (!candidate.IsAlive || candidate.Builder == null || candidate.Gathering is not GatheringState job)
            {
                continue;
            }

            BuildingState? station = w.Building(job.Station);
            int stationWorkers = 1;
            float scarcityPenalty = 0f;
            if (station != null)
            {
                stationWorkers = StationCount(station.Definition, woodCount, oreCount, crystalCount);
                if (station.Definition == BotDefinitions.WoodStation && stockpile[BotDefinitions.Wood] <= stockpile[BotDefinitions.Ore] + 30)
                {
                    scarcityPenalty = 80f;
                }
                else if (station.Definition == BotDefinitions.CrystalStation && stockpile[BotDefinitions.Crystal] < 16)
                {
                    scarcityPenalty = 60f;
                }
            }

            float dist = BotWorld.HorizontalDistance(candidate.Position, site.Position);
            float score = dist
                + scarcityPenalty
                + (stationWorkers < minDonorWorkers ? 200f : 0f)
                + (job.HasCargo ? 50f : 0f);

            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    private static void RebalanceIfStationStarved(
        BotWorld w,
        BuildingState? starvedStation,
        ref int starvedCount,
        BuildingState? donorA,
        ref int donorACount,
        BuildingState? donorB,
        ref int donorBCount,
        int minDonorWorkers)
    {
        if (starvedStation == null || starvedCount > 0)
        {
            return;
        }

        DefinitionId donorType;
        bool useA;
        if (donorA != null && donorACount >= minDonorWorkers && donorACount >= donorBCount)
        {
            donorType = donorA.Definition;
            useA = true;
        }
        else if (donorB != null && donorBCount >= minDonorWorkers)
        {
            donorType = donorB.Definition;
            useA = false;
        }
        else
        {
            return;
        }

        foreach (RobotState r in w.Robots)
        {
            if (!r.IsAlive || r.Gathering is not GatheringState job)
            {
                continue;
            }

            if (w.Building(job.Station) is BuildingState station && station.Definition == donorType && !job.HasCargo
                && w.ForRobot(MatchOrderKind.AssignWorker, r.Id, starvedStation.Id).Applied)
            {
                starvedCount++;
                if (useA)
                {
                    donorACount--;
                }
                else
                {
                    donorBCount--;
                }

                return;
            }
        }
    }

    private static BuildingState? PickStationNeedingWorker(
        BuildingState? woodStation,
        BuildingState? oreStation,
        BuildingState? crystalStation,
        int woodCount,
        int oreCount,
        int crystalCount,
        GoodAmounts stockpile)
    {
        if (crystalStation != null && crystalCount == 0)
        {
            return crystalStation;
        }

        if (woodStation != null && woodCount == 0)
        {
            return woodStation;
        }

        if (oreStation != null && oreCount == 0)
        {
            return oreStation;
        }

        BuildingState? best = null;
        int bestCount = int.MaxValue;
        int bestAmount = int.MaxValue;

        if (woodStation != null && (woodCount < bestCount || (woodCount == bestCount && stockpile[BotDefinitions.Wood] < bestAmount)))
        {
            best = woodStation;
            bestCount = woodCount;
            bestAmount = stockpile[BotDefinitions.Wood];
        }

        if (oreStation != null && (oreCount < bestCount || (oreCount == bestCount && stockpile[BotDefinitions.Ore] < bestAmount)))
        {
            best = oreStation;
            bestCount = oreCount;
            bestAmount = stockpile[BotDefinitions.Ore];
        }

        if (crystalStation != null && (crystalCount < bestCount || (crystalCount == bestCount && stockpile[BotDefinitions.Crystal] < bestAmount)))
        {
            best = crystalStation;
        }

        return best;
    }

    private static int StationCount(DefinitionId type, int wood, int ore, int crystal)
    {
        if (type == BotDefinitions.WoodStation)
        {
            return wood;
        }

        if (type == BotDefinitions.OreStation)
        {
            return ore;
        }

        return type == BotDefinitions.CrystalStation ? crystal : 1;
    }

    private static void IncrementStationCount(DefinitionId type, ref int wood, ref int ore, ref int crystal)
    {
        if (type == BotDefinitions.WoodStation)
        {
            wood++;
        }
        else if (type == BotDefinitions.OreStation)
        {
            ore++;
        }
        else if (type == BotDefinitions.CrystalStation)
        {
            crystal++;
        }
    }
}
