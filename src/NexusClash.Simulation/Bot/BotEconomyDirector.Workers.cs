using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Puts the Bot's Workers to work: builders on Construction sites and gatherers on the Stations of
/// whichever Raw resources its Faction gathers, spread so that no Station is left without one.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    private struct ConstructionSiteEntry
    {
        public BuildingState Site;
        public int BuilderCount;
    }

    private readonly List<RobotState> _idleWorkersBuffer = new();
    private readonly List<RobotState> _gatheringWorkersBuffer = new();
    private readonly List<ConstructionSiteEntry> _constructionSitesBuffer = new();

    /// <summary>The finished Station with Deposits left for each of the roster's Station Goods; null where the Side has none.</summary>
    private readonly List<BuildingState?> _stations = new();

    /// <summary>How many Workers gather each of the roster's Station Goods.</summary>
    private readonly List<int> _staff = new();

    public void TickWorkers(BotWorld w)
    {
        BotTuningRecord tuning = w.Tuning;
        FindStations(w);

        _constructionSitesBuffer.Clear();
        foreach (BuildingState b in w.Buildings)
        {
            if (b.IsAlive && b.IsUnderConstruction)
            {
                _constructionSitesBuffer.Add(new ConstructionSiteEntry { Site = b, BuilderCount = 0 });
            }
        }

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
            CountStaff(w, assigned!);
        }

        if (_constructionSitesBuffer.Count > 0)
        {
            AssignIdleWorkersToSites(w, maxPerSite: 1);

            if (CountStations() == 0 && _idleWorkersBuffer.Count > 0)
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

                RobotState? donor = PickGatheringDonorForSite(w, entry.Site, w.Stockpile, tuning.MinDonorStationWorkers);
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
                    CountStaff(w, cargoStation);
                    continue;
                }
            }

            BuildingState? chosenStation = PickStationNeedingWorker(w, w.Match.Definitions.GetRobot(worker.Definition), w.Stockpile);

            if (chosenStation != null && w.ForRobot(MatchOrderKind.AssignWorker, worker.Id, chosenStation.Id).Applied)
            {
                CountStaff(w, chosenStation);
            }
        }

        for (int starved = _stations.Count - 1; starved >= 0; starved--)
        {
            RebalanceIfStationStarved(w, starved, tuning.MinDonorStationWorkers);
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
        BotWorld w, BuildingState site, GoodAmounts stockpile, int minDonorWorkers)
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
                DefinitionId? good = w.StationGoodOf(station);
                int index = w.Roster.StationIndexOf(good);
                stationWorkers = index >= 0 ? _staff[index] : 1;
                scarcityPenalty = ScarcityPenalty(w.Roster.Plan, good, stockpile);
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

    /// <summary>The walking distance it is worth to leave a gatherer of <paramref name="good"/> at its Station.</summary>
    private static float ScarcityPenalty(BotPlanRecord plan, DefinitionId? good, GoodAmounts stockpile)
    {
        foreach (BotScarceGoodRecord scarce in plan.ScarceGoods)
        {
            int comparedTo = scarce.ComparedTo is DefinitionId other ? stockpile[other] : 0;
            if (scarce.Good == good && stockpile[scarce.Good] < comparedTo + scarce.Below)
            {
                return scarce.DonorPenalty;
            }
        }

        return 0f;
    }

    /// <summary>Moves one Worker without cargo to the Station at <paramref name="starved"/> when it has none and another can spare one.</summary>
    private void RebalanceIfStationStarved(BotWorld w, int starved, int minDonorWorkers)
    {
        if (_stations[starved] is not BuildingState starvedStation || _staff[starved] > 0)
        {
            return;
        }

        int donor = FindDonorStation(starved, minDonorWorkers);
        if (donor < 0)
        {
            return;
        }

        foreach (RobotState r in w.Robots)
        {
            if (!r.IsAlive || r.Gathering is not GatheringState job || job.HasCargo || !Gathers(w, r, starved))
            {
                continue;
            }

            if (w.Building(job.Station) is BuildingState station && w.Roster.StationIndexOf(w.StationGoodOf(station)) == donor
                && w.ForRobot(MatchOrderKind.AssignWorker, r.Id, starvedStation.Id).Applied)
            {
                _staff[starved]++;
                _staff[donor]--;
                return;
            }
        }
    }

    /// <summary>
    /// The Station with the most Workers, the first of equals, with at least <paramref name="minDonorWorkers"/>;
    /// -1 with none. One with fewer than a later Station gives none up, even when that one has run out
    /// of Deposits: its Workers are about to be free.
    /// </summary>
    private int FindDonorStation(int starved, int minDonorWorkers)
    {
        for (int i = 0; i < _stations.Count; i++)
        {
            if (i == starved || _stations[i] == null || _staff[i] < minDonorWorkers)
            {
                continue;
            }

            bool hasMost = true;
            for (int later = i + 1; later < _stations.Count; later++)
            {
                hasMost &= later == starved || _staff[later] <= _staff[i];
            }

            if (hasMost)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// The Station <paramref name="worker"/> should gather for: the first without a Worker in the
    /// roster's staffing order, else the one with the fewest, and of those the one whose Good the
    /// Stockpile holds least of. Null when there is none it can gather for.
    /// </summary>
    private BuildingState? PickStationNeedingWorker(BotWorld w, RobotRecord worker, GoodAmounts stockpile)
    {
        foreach (int i in w.Roster.StaffingOrder)
        {
            if (_stations[i] != null && _staff[i] == 0 && Gathers(w, worker, i))
            {
                return _stations[i];
            }
        }

        BuildingState? best = null;
        int bestCount = int.MaxValue;
        int bestAmount = int.MaxValue;
        for (int i = 0; i < _stations.Count; i++)
        {
            if (_stations[i] == null || !Gathers(w, worker, i))
            {
                continue;
            }

            int amount = stockpile[w.Roster.StationGoods[i]];
            if (_staff[i] < bestCount || (_staff[i] == bestCount && amount < bestAmount))
            {
                best = _stations[i];
                bestCount = _staff[i];
                bestAmount = amount;
            }
        }

        return best;
    }

    private static bool Gathers(BotWorld w, RobotState robot, int station) =>
        Gathers(w, w.Match.Definitions.GetRobot(robot.Definition), station);

    private static bool Gathers(BotWorld w, RobotRecord robot, int station) =>
        robot.Gathering?.Gathers(w.Roster.StationGoods[station]) == true;

    /// <summary>Lists the Side's working Stations again, with no Workers counted yet.</summary>
    private void FindStations(BotWorld w)
    {
        _stations.Clear();
        _staff.Clear();
        foreach (DefinitionId good in w.Roster.StationGoods)
        {
            _stations.Add(w.FindBestOperationalStationWithDeposits(good));
            _staff.Add(0);
        }
    }

    private int CountStations() => _stations.Count(station => station != null);

    private void CountStaff(BotWorld w, BuildingState station)
    {
        int index = w.Roster.StationIndexOf(w.StationGoodOf(station));
        if (index >= 0)
        {
            _staff[index]++;
        }
    }
}
