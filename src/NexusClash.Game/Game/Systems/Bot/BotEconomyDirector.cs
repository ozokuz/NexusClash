using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Buildings.RobotFactory;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Simulation.Robots;

namespace NexusClash.Systems.Bot;

/// <summary>Drives opening build order, bottleneck factory expansion, Worker staffing, and Robot Factory queueing for the Bot.</summary>
internal sealed partial class BotEconomyDirector
{
    private struct ConstructionSiteEntry
    {
        public Building Site;
        public int BuilderCount;
    }

    private readonly BotPlacementPlanner _placement;
    private readonly List<Robot> _idleWorkersBuffer = new();
    private readonly List<Robot> _gatheringWorkersBuffer = new();
    private readonly List<ConstructionSiteEntry> _constructionSitesBuffer = new();
    private BotOpeningStage _openingStage = BotOpeningStage.WoodStation;

    public BotEconomyDirector(BotPlacementPlanner placementPlanner)
    {
        _placement = placementPlanner;
    }

    public BotOpeningStage OpeningStage => _openingStage;

    public void Reset()
    {
        _openingStage = BotOpeningStage.WoodStation;
    }

    public void TickEconomyAndConstruction(SideId controlledSide, MatchController controller, SideState side, bool hasFullReserve)
    {
        MatchConfig config = controller.Config!;
        BotTuningValues tuning = BotQueries.ResolveTuning(config);
        GoodAmounts stockpile = controller.GoodsOf(side.Side);
        Building? ownHq = side.HQ;

        if (!BotQueries.HasActiveOrBuildingStationServingDeposits(controller, side, BuildingType.WoodStation, RawResourceType.Wood))
        {
            _openingStage = BotOpeningStage.WoodStation;
            _placement.TryPlaceResourceStation(controlledSide, controller, side, BuildingType.WoodStation, RawResourceType.Wood);
            return;
        }

        if (!BotQueries.HasActiveOrBuildingStationServingDeposits(controller, side, BuildingType.OreStation, RawResourceType.Ore))
        {
            _openingStage = BotOpeningStage.OreStation;
            _placement.TryPlaceResourceStation(controlledSide, controller, side, BuildingType.OreStation, RawResourceType.Ore);
            return;
        }

        if (BotQueries.CountBuildings(side, BuildingType.MetalFactory) == 0)
        {
            _openingStage = BotOpeningStage.MetalFactory;
            _placement.TryPlaceNearHq(controlledSide, controller, side, BuildingType.MetalFactory, ownHq);
            return;
        }

        if (!BotQueries.HasActiveOrBuildingStationServingDeposits(controller, side, BuildingType.CrystalStation, RawResourceType.Crystal))
        {
            _openingStage = BotOpeningStage.CrystalStation;
            _placement.TryPlaceResourceStation(controlledSide, controller, side, BuildingType.CrystalStation, RawResourceType.Crystal);
            return;
        }

        if (BotQueries.CountBuildings(side, BuildingType.RobotFactory) == 0)
        {
            _openingStage = BotOpeningStage.RobotFactory;
            _placement.TryPlaceNearHq(controlledSide, controller, side, BuildingType.RobotFactory, ownHq);
            return;
        }

        if (BotQueries.CountBuildings(side, BuildingType.MunitionsFactory) == 0)
        {
            _openingStage = BotOpeningStage.MunitionsFactory;
            _placement.TryPlaceNearHq(controlledSide, controller, side, BuildingType.MunitionsFactory, ownHq);
            return;
        }

        _openingStage = BotOpeningStage.Complete;

        if (TickSecondHq(controlledSide, controller, side, hasFullReserve))
        {
            return;
        }

        int metalFactories = BotQueries.CountBuildings(side, BuildingType.MetalFactory);
        if (metalFactories < tuning.MaxMetalFactories
            && stockpile.Metal < config.CombatRobotBuildCost.Metal * tuning.SecondRobotFactoryCostMultiplier
            && controller.Goods.CanAfford(side.Side, GoodsContext.SideWide, config.GetBuildingCost(BuildingType.MetalFactory))
            && stockpile.Wood >= tuning.SecondMetalFactoryWoodThreshold
            && stockpile.Ore >= tuning.SecondMetalFactoryOreThreshold)
        {
            if (_placement.TryPlaceNearHq(controlledSide, controller, side, BuildingType.MetalFactory, ownHq))
            {
                return;
            }
        }

        int munitionsFactories = BotQueries.CountBuildings(side, BuildingType.MunitionsFactory);
        if (munitionsFactories < tuning.MaxMunitionsFactories
            && stockpile.Ammo < config.CombatRobotMagazineCapacity
            && stockpile.Metal >= tuning.SecondMunitionsFactoryMetalThreshold
            && controller.Goods.CanAfford(side.Side, GoodsContext.SideWide, config.GetBuildingCost(BuildingType.MunitionsFactory))
            && stockpile.Wood >= tuning.SecondMunitionsFactoryWoodThreshold
            && stockpile.Ore >= tuning.SecondMunitionsFactoryOreThreshold)
        {
            if (_placement.TryPlaceNearHq(controlledSide, controller, side, BuildingType.MunitionsFactory, ownHq))
            {
                return;
            }
        }

        int robotFactories = BotQueries.CountBuildings(side, BuildingType.RobotFactory);
        if (robotFactories < tuning.MaxRobotFactories
            && stockpile.Metal >= config.CombatRobotBuildCost.Metal * tuning.SecondRobotFactoryCostMultiplier
            && stockpile.Crystal >= config.CombatRobotBuildCost.Crystal * tuning.SecondRobotFactoryCostMultiplier
            && controller.Goods.CanAfford(side.Side, GoodsContext.SideWide, config.GetBuildingCost(BuildingType.RobotFactory)))
        {
            _placement.TryPlaceNearHq(controlledSide, controller, side, BuildingType.RobotFactory, ownHq);
        }
    }

    public void TickWorkers(MatchController controller, SideState side)
    {
        BotTuningValues tuning = BotQueries.ResolveTuning(controller.Config);
        Building? woodStation = BotQueries.FindBestOperationalStationWithDeposits(controller, side, BuildingType.WoodStation, RawResourceType.Wood);
        Building? oreStation = BotQueries.FindBestOperationalStationWithDeposits(controller, side, BuildingType.OreStation, RawResourceType.Ore);
        Building? crystalStation = BotQueries.FindBestOperationalStationWithDeposits(controller, side, BuildingType.CrystalStation, RawResourceType.Crystal);

        _constructionSitesBuffer.Clear();
        IReadOnlyList<Building> buildings = side.Buildings;
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b != null && GodotObject.IsInstanceValid(b) && b.IsAlive && b.IsUnderConstruction)
            {
                _constructionSitesBuffer.Add(new ConstructionSiteEntry { Site = b, BuilderCount = 0 });
            }
        }

        int woodCount = 0;
        int oreCount = 0;
        int crystalCount = 0;
        _idleWorkersBuffer.Clear();
        _gatheringWorkersBuffer.Clear();

        IReadOnlyList<Robot> robots = side.Robots;
        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive || robot.Type != RobotType.Worker || robot.Worker == null)
            {
                continue;
            }

            if (_placement.IsActiveStationScout(robot))
            {
                continue;
            }

            WorkerBehavior worker = robot.Worker;
            Building? assignedSite = worker.AssignedConstructionSite;
            bool activelyBuilding = (worker.State == WorkerState.MovingToConstructionSite || worker.State == WorkerState.Building)
                && assignedSite != null
                && GodotObject.IsInstanceValid(assignedSite)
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

            Building? assigned = worker.AssignedStation;
            bool activelyWorking = worker.State != WorkerState.Idle
                && assigned != null
                && GodotObject.IsInstanceValid(assigned)
                && assigned.IsOperational;

            if (!activelyWorking)
            {
                _idleWorkersBuffer.Add(robot);
                continue;
            }

            _gatheringWorkersBuffer.Add(robot);
            IncrementStationCount(assigned!.Type, ref woodCount, ref oreCount, ref crystalCount);
        }

        if (_constructionSitesBuffer.Count > 0)
        {
            AssignIdleWorkersToSites(maxPerSite: 1);

            bool hasAnyOperationalStation = woodStation != null || oreStation != null || crystalStation != null;
            if (!hasAnyOperationalStation && _idleWorkersBuffer.Count > 0)
            {
                AssignIdleWorkersToSites(maxPerSite: 2);
            }

            for (int s = 0; s < _constructionSitesBuffer.Count; s++)
            {
                ConstructionSiteEntry entry = _constructionSitesBuffer[s];
                if (entry.BuilderCount > 0)
                {
                    continue;
                }

                Robot? donor = PickGatheringDonorForSite(entry.Site, controller.GoodsOf(side.Side), woodCount, oreCount, crystalCount, tuning.MinDonorStationWorkers);
                if (donor != null && RobotCommandService.IssueBuildOrder(donor, entry.Site).AnyAccepted)
                {
                    entry.BuilderCount++;
                    _constructionSitesBuffer[s] = entry;
                    _gatheringWorkersBuffer.Remove(donor);
                }
            }
        }

        for (int i = 0; i < _idleWorkersBuffer.Count; i++)
        {
            Robot worker = _idleWorkersBuffer[i];
            WorkerBehavior? behavior = worker.Worker;
            if (behavior == null)
            {
                continue;
            }

            if (behavior.HasCargo)
            {
                Building? cargoStation = BotQueries.FindOperationalStationByResource(side, behavior.CargoType);
                if (cargoStation != null && RobotCommandService.IssueAssignWorkerOrder(worker, cargoStation).AnyAccepted)
                {
                    IncrementStationCount(cargoStation.Type, ref woodCount, ref oreCount, ref crystalCount);
                    continue;
                }
            }

            Building? chosenStation = PickStationNeedingWorker(
                woodStation, oreStation, crystalStation,
                woodCount, oreCount, crystalCount,
                controller.GoodsOf(side.Side));

            if (chosenStation != null && RobotCommandService.IssueAssignWorkerOrder(worker, chosenStation).AnyAccepted)
            {
                IncrementStationCount(chosenStation.Type, ref woodCount, ref oreCount, ref crystalCount);
            }
        }

        int minDonor = tuning.MinDonorStationWorkers;
        RebalanceIfStationStarved(side, crystalStation, ref crystalCount, woodStation, ref woodCount, oreStation, ref oreCount, minDonor);
        RebalanceIfStationStarved(side, oreStation, ref oreCount, woodStation, ref woodCount, crystalStation, ref crystalCount, minDonor);
        RebalanceIfStationStarved(side, woodStation, ref woodCount, oreStation, ref oreCount, crystalStation, ref crystalCount, minDonor);
    }

    public void TickRobotProduction(MatchController controller, SideState side, bool hasFullReserve)
    {
        MatchConfig config = controller.Config!;
        BotTuningValues tuning = BotQueries.ResolveTuning(config);
        if (side.UsedRobotCap >= config.MaxRobotsPerSide)
        {
            return;
        }

        int liveWorkers = BotQueries.CountLiveRobots(side, RobotType.Worker);
        int queuedWorkers = BotQueries.CountQueuedOrBuildingRobots(side, RobotType.Worker);
        int totalWorkers = liveWorkers + queuedWorkers;

        int activeStationTypes = 0;
        if (BotQueries.FindBestOperationalStationWithDeposits(controller, side, BuildingType.WoodStation, RawResourceType.Wood) != null)
        {
            activeStationTypes++;
        }

        if (BotQueries.FindBestOperationalStationWithDeposits(controller, side, BuildingType.OreStation, RawResourceType.Ore) != null)
        {
            activeStationTypes++;
        }

        if (BotQueries.FindBestOperationalStationWithDeposits(controller, side, BuildingType.CrystalStation, RawResourceType.Crystal) != null)
        {
            activeStationTypes++;
        }

        int desiredWorkers = _openingStage == BotOpeningStage.Complete && hasFullReserve
            ? Mathf.Max(tuning.PostOpeningDesiredWorkersMin, activeStationTypes * 2)
            : Mathf.Max(tuning.OpeningDesiredWorkersMin, activeStationTypes);
        desiredWorkers = Mathf.Min(desiredWorkers, tuning.MaxDesiredWorkers);

        IReadOnlyList<Building> buildings = side.Buildings;
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b == null || !GodotObject.IsInstanceValid(b) || !b.IsOperational || b.Type != BuildingType.RobotFactory || b.RobotFactory == null)
            {
                continue;
            }

            RobotFactory factory = b.RobotFactory;
            if (factory.HasActiveBuild || factory.WaitingCount > 0)
            {
                continue;
            }

            RobotType nextType = totalWorkers < desiredWorkers
                ? RobotType.Worker
                : RobotType.CombatRobot;

            if (factory.EnqueueRobot(nextType, controller))
            {
                if (nextType == RobotType.Worker)
                {
                    totalWorkers++;
                }
            }
        }
    }

    private void AssignIdleWorkersToSites(int maxPerSite)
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
                    float sqr = BotQueries.HorizontalSqrDistance(BotQueries.GetWorldPosition(_idleWorkersBuffer[i]), BotQueries.GetWorldPosition(entry.Site));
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

                Robot candidate = _idleWorkersBuffer[bestIdx];
                if (RobotCommandService.IssueBuildOrder(candidate, entry.Site).AnyAccepted)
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

    private Robot? PickGatheringDonorForSite(Building site, GoodAmounts? stockpile, int woodCount, int oreCount, int crystalCount, int minDonorWorkers)
    {
        Robot? best = null;
        float bestScore = float.MaxValue;
        Vector3 sitePos = BotQueries.GetWorldPosition(site);

        for (int i = 0; i < _gatheringWorkersBuffer.Count; i++)
        {
            Robot candidate = _gatheringWorkersBuffer[i];
            if (candidate == null || !GodotObject.IsInstanceValid(candidate) || !candidate.IsAlive || candidate.Worker == null)
            {
                continue;
            }

            Building? station = candidate.Worker.AssignedStation;
            int stationWorkers = 1;
            float scarcityPenalty = 0f;
            if (station != null && GodotObject.IsInstanceValid(station))
            {
                stationWorkers = station.Type switch
                {
                    BuildingType.WoodStation => woodCount,
                    BuildingType.OreStation => oreCount,
                    BuildingType.CrystalStation => crystalCount,
                    _ => 1
                };

                if (stockpile != null)
                {
                    if (station.Type == BuildingType.WoodStation && stockpile.Value.Wood <= stockpile.Value.Ore + 30)
                    {
                        scarcityPenalty = 80f;
                    }
                    else if (station.Type == BuildingType.CrystalStation && stockpile.Value.Crystal < 16)
                    {
                        scarcityPenalty = 60f;
                    }
                }
            }

            float dist = Mathf.Sqrt(BotQueries.HorizontalSqrDistance(BotQueries.GetWorldPosition(candidate), sitePos));
            float score = dist
                + scarcityPenalty
                + (stationWorkers < minDonorWorkers ? 200f : 0f)
                + (candidate.Worker.HasCargo ? 50f : 0f);

            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    private static void RebalanceIfStationStarved(
        SideState side,
        Building? starvedStation,
        ref int starvedCount,
        Building? donorA,
        ref int donorACount,
        Building? donorB,
        ref int donorBCount,
        int minDonorWorkers)
    {
        if (starvedStation == null || starvedCount > 0)
        {
            return;
        }

        BuildingType donorType;
        bool useA;
        if (donorA != null && donorACount >= minDonorWorkers && donorACount >= donorBCount)
        {
            donorType = donorA.Type;
            useA = true;
        }
        else if (donorB != null && donorBCount >= minDonorWorkers)
        {
            donorType = donorB.Type;
            useA = false;
        }
        else
        {
            return;
        }

        IReadOnlyList<Robot> robots = side.Robots;
        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive || r.Type != RobotType.Worker || r.Worker == null)
            {
                continue;
            }

            if (r.Worker.AssignedStation != null
                && GodotObject.IsInstanceValid(r.Worker.AssignedStation)
                && r.Worker.AssignedStation.Type == donorType
                && !r.Worker.HasCargo)
            {
                if (RobotCommandService.IssueAssignWorkerOrder(r, starvedStation).AnyAccepted)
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
    }

    private static Building? PickStationNeedingWorker(
        Building? woodStation,
        Building? oreStation,
        Building? crystalStation,
        int woodCount,
        int oreCount,
        int crystalCount,
        GoodAmounts? stockpile)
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

        Building? best = null;
        int bestCount = int.MaxValue;
        int bestAmount = int.MaxValue;

        int woodAmt = stockpile?.Wood ?? 0;
        int oreAmt = stockpile?.Ore ?? 0;
        int crystalAmt = stockpile?.Crystal ?? 0;

        if (woodStation != null && (woodCount < bestCount || (woodCount == bestCount && woodAmt < bestAmount)))
        {
            best = woodStation;
            bestCount = woodCount;
            bestAmount = woodAmt;
        }

        if (oreStation != null && (oreCount < bestCount || (oreCount == bestCount && oreAmt < bestAmount)))
        {
            best = oreStation;
            bestCount = oreCount;
            bestAmount = oreAmt;
        }

        if (crystalStation != null && (crystalCount < bestCount || (crystalCount == bestCount && crystalAmt < bestAmount)))
        {
            best = crystalStation;
        }

        return best;
    }

    private static void IncrementStationCount(BuildingType type, ref int wood, ref int ore, ref int crystal)
    {
        switch (type)
        {
            case BuildingType.WoodStation: wood++; break;
            case BuildingType.OreStation: ore++; break;
            case BuildingType.CrystalStation: crystal++; break;
        }
    }
}
