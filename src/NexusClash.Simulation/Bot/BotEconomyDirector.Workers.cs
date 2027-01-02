using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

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

    private readonly List<UnitState> _idleWorkersBuffer = new();
    private readonly List<UnitState> _gatheringWorkersBuffer = new();

    /// <summary>The idle Workers left free to haul (<see cref="LeaveHaulersFree"/>).</summary>
    private readonly List<UnitState> _haulersBuffer = new();
    private readonly List<ConstructionSiteEntry> _constructionSitesBuffer = new();

    /// <summary>The finished Station with Deposits left for each of the roster's Station Goods; null where the Side has none, or enough of the Good.</summary>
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
            if (b.IsAlive && b.IsUnderConstruction && !w.IsBuiltByCrew(b))
            {
                _constructionSitesBuffer.Add(new ConstructionSiteEntry { Site = b, BuilderCount = 0 });
            }
        }

        if (IsShortOfFood(w) && _constructionSitesBuffer.FindIndex(entry => IsForFood(w, entry.Site)) is > 0 and int meals)
        {
            ConstructionSiteEntry first = _constructionSitesBuffer[meals];
            _constructionSitesBuffer.RemoveAt(meals);
            _constructionSitesBuffer.Insert(0, first);
        }

        FindShortage(w);
        _idleWorkersBuffer.Clear();
        _gatheringWorkersBuffer.Clear();

        if (w.Match.Piles.Count > 0)
        {
            w.GetVisibleEnemyUnits(_enemiesNearPiles);
        }

        foreach (UnitState unit in w.Units)
        {
            // One that is hurt takes no work, and whoever asked it first would never ask the others.
            if (!unit.IsAlive || unit.Hurt != null || (unit.Gathering == null && unit.Builder == null))
            {
                continue;
            }

            if (w.IsAbroad(unit.Id) || IsGoingInside(w, unit) || _placement.IsActiveStationScout(w, unit.Id) || _placement.IsLookout(w, unit.Id) || IsRoadScout(w, unit.Id))
            {
                continue;
            }

            BuildingState? assignedSite = w.Building(unit.Builder?.ConstructionSite ?? EntityId.None);
            bool activelyBuilding = unit.Builder is { Phase: not BuilderPhase.Idle }
                && assignedSite != null
                && assignedSite.IsAlive
                && (assignedSite.IsUnderConstruction || unit.Builder.RepairHpPerSecond > 0f);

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

            if (IsPayingBill(w, unit) || IsSupplyingSite(w, unit) || IsSupplyingFactory(w, unit) || IsEmptyingTray(w, unit) || IsFeedingFire(w, unit) || w.Match.RoadWorkOf(unit.Id) != null)
            {
                continue;
            }

            if (IsGatheringPile(unit) && !IsPileInDanger(w, unit))
            {
                continue;
            }

            BuildingState? assigned = w.Building(unit.Gathering?.Station ?? EntityId.None);
            bool activelyWorking = unit.Gathering is { Phase: not GatheringPhase.Idle, Pile.IsNone: true } && assigned != null && assigned.IsOperational;
            bool isLeft = activelyWorking && !unit.Gathering!.HasCargo && w.StationGoodOf(assigned!) is DefinitionId gathered
                && (HasEnoughOf(w, gathered) || (CountStations() > 0 && LeavesInPeace(w, gathered)));
            if (!activelyWorking || isLeft)
            {
                _idleWorkersBuffer.Add(unit);
                continue;
            }

            _gatheringWorkersBuffer.Add(unit);
            CountStaff(w, assigned!);
        }

        FreeWorkersFromFuel(w);
        SendWorkersToHelp(w);
        CallWaitingBuildersAway(w);
        LeaveHaulersFree(w);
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
                if (entry.BuilderCount >= BuildersWantedAt(w, entry.Site) || !IsReadyToBuild(w, entry.Site))
                {
                    continue;
                }

                UnitState? donor = (entry.BuilderCount == 0 ? WaitingBuilderFor(w, entry.Site) : null) ?? PickGatheringDonorForSite(w, entry.Site, w.Stockpile, tuning.MinDonorStationWorkers);
                if (donor != null && w.ForUnit(MatchOrderKind.Build, donor.Id, entry.Site.Id).Applied)
                {
                    entry.BuilderCount++;
                    _constructionSitesBuffer[s] = entry;
                    _gatheringWorkersBuffer.Remove(donor);
                }
            }
        }

        SendWorkersToFires(w);
        SendWorkersToFarSites(w);
        SupplyFarFactories(w);
        EmptyFarTrays(w);
        SendWorkersToBill(w);
        SendWorkersToPiles(w);
        foreach (UnitState worker in _idleWorkersBuffer)
        {
            if (worker.Gathering is not GatheringState job)
            {
                continue;
            }

            if (job.HasCargo && job.CargoType is DefinitionId cargo)
            {
                BuildingState? cargoStation = w.FindOperationalStationByResource(cargo);
                if (cargoStation != null && w.ForUnit(MatchOrderKind.AssignWorker, worker.Id, cargoStation.Id).Applied)
                {
                    CountStaff(w, cargoStation);
                    continue;
                }
            }

            BuildingState? chosenStation = PickStationNeedingWorker(w, w.Match.Definitions.GetUnit(worker.Definition), w.Stockpile);

            if (chosenStation != null && w.ForUnit(MatchOrderKind.AssignWorker, worker.Id, chosenStation.Id).Applied)
            {
                CountStaff(w, chosenStation);
            }
            else if (w.Match.Stores != null && w.Hq != null && job is { Phase: not GatheringPhase.Idle, HasCargo: false } && w.Building(job.Station) is BuildingState at && w.StationGoodOf(at) is DefinitionId plenty && HasEnoughOf(w, plenty))
            {
                CallHome(w, worker);
            }
        }

        SendGathererToShortage(w);
        for (int starved = _stations.Count - 1; starved >= 0 && _shortOf < 0; starved--)
        {
            RebalanceIfStationStarved(w, starved, tuning.MinDonorStationWorkers);
        }

        if (w.Roster.Plan.StaffsByNeed)
        {
            MoveToScarcestGood(w, tuning.MinDonorStationWorkers);
        }
    }

    /// <summary>One, or two while the ground has to be cleared and each load of that carried home: one alone would be away most of the time.</summary>
    private static int BuildersWantedAt(BotWorld w, BuildingState site) => site.WaitsForGround && w.Match.Mode.CarriesClearedGoods ? 2 : 1;

    private void AssignIdleWorkersToSites(BotWorld w, int maxPerSite)
    {
        for (int s = 0; s < _constructionSitesBuffer.Count && _idleWorkersBuffer.Count > 0; s++)
        {
            ConstructionSiteEntry entry = _constructionSitesBuffer[s];
            if (!IsReadyToBuild(w, entry.Site))
            {
                continue;
            }

            while (entry.BuilderCount < SimMath.Max(maxPerSite, BuildersWantedAt(w, entry.Site)) && (entry.BuilderCount == 0 || w.Match.HasGoodsToBuild(entry.Site)) && _idleWorkersBuffer.Count > 0)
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

                UnitState candidate = _idleWorkersBuffer[bestIdx];
                if (w.ForUnit(MatchOrderKind.Build, candidate.Id, entry.Site.Id).Applied)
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

    private UnitState? PickGatheringDonorForSite(
        BotWorld w, BuildingState site, GoodAmounts stockpile, int minDonorWorkers)
    {
        UnitState? best = null;
        float bestScore = float.MaxValue;

        foreach (UnitState candidate in _gatheringWorkersBuffer)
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
                + (stationWorkers < minDonorWorkers ? w.Roster.Plan.UnderstaffedDonorPenalty : 0f)
                + (job.HasCargo ? w.Roster.Plan.CargoDonorPenalty : 0f);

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
        if (donor < 0 || FeedsTheHungry(w, donor))
        {
            return;
        }

        foreach (UnitState r in w.Units)
        {
            if (!r.IsAlive || r.Gathering is not GatheringState job || job.HasCargo || !Gathers(w, r, starved))
            {
                continue;
            }

            if (w.Building(job.Station) is BuildingState station && w.Roster.StationIndexOf(w.StationGoodOf(station)) == donor
                && w.ForUnit(MatchOrderKind.AssignWorker, r.Id, starvedStation.Id).Applied)
            {
                _staff[starved]++;
                _staff[donor]--;
                return;
            }
        }
    }

    /// <summary>Moves one Worker without cargo from a Station that can spare it to the one whose Good the Stockpile holds far less of.</summary>
    private void MoveToScarcestGood(BotWorld w, int minDonorWorkers)
    {
        GoodAmounts stockpile = w.Stockpile;
        int scarcest = -1;
        for (int i = 0; i < _stations.Count; i++)
        {
            if (_stations[i] != null && (scarcest < 0 || HeldOf(i) < HeldOf(scarcest)))
            {
                scarcest = i;
            }
        }

        UnitState? mover = scarcest < 0 ? null : _gatheringWorkersBuffer.Find(unit => unit is { IsAlive: true, Gathering: { HasCargo: false } job }
            && w.Building(job.Station) is BuildingState at && w.Roster.StationIndexOf(w.StationGoodOf(at)) is >= 0 and int from
            && from != scarcest && !FeedsTheHungry(w, from) && _staff[from] >= minDonorWorkers && HeldOf(from) > (HeldOf(scarcest) * 2) + w.Tuning.NeedStaffingMargin && Gathers(w, unit, scarcest));
        if (mover != null)
        {
            w.ForUnit(MatchOrderKind.AssignWorker, mover.Id, _stations[scarcest]!.Id);
        }

        int HeldOf(int station) => stockpile[w.Roster.StationGoods[station]];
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
    /// roster's staffing order, else the one with the fewest for how fast it gathers, and of those the one whose Good the
    /// Stockpile holds least of; whichever Good that is for a plan that staffs by need. Null when there is none it can gather for.
    /// </summary>
    private BuildingState? PickStationNeedingWorker(BotWorld w, UnitRecord worker, GoodAmounts stockpile)
    {
        if (_shortOf >= 0 && Gathers(w, worker, _shortOf))
        {
            return _stations[_shortOf];
        }

        foreach (int i in w.Roster.StaffingOrder)
        {
            if (_stations[i] != null && _staff[i] == 0 && Gathers(w, worker, i))
            {
                return _stations[i];
            }
        }

        BuildingState? best = null;
        float bestStaff = float.MaxValue;
        int bestAmount = int.MaxValue;
        for (int i = 0; i < _stations.Count; i++)
        {
            if (_stations[i] == null || !Gathers(w, worker, i) || (_staff[i] > 0 && HasFuelEnough(w, i)))
            {
                continue;
            }

            int amount = stockpile[w.Roster.StationGoods[i]];
            float staff = StaffWorth(w, i);
            bool isBetter = w.Roster.Plan.StaffsByNeed
                ? amount < bestAmount
                : staff < bestStaff || (staff == bestStaff && amount < bestAmount);
            if (isBetter)
            {
                best = _stations[i];
                bestStaff = staff;
                bestAmount = amount;
            }
        }

        return best;
    }

    private static bool Gathers(BotWorld w, UnitState unit, int station) =>
        Gathers(w, w.Match.Definitions.GetUnit(unit.Definition), station);

    private static bool Gathers(BotWorld w, UnitRecord unit, int station) =>
        unit.Gathering?.Gathers(w.Roster.StationGoods[station]) == true;

    /// <summary>Lists the Side's working Stations again, with no Workers counted yet.</summary>
    private void FindStations(BotWorld w)
    {
        _stations.Clear();
        _staff.Clear();
        foreach (DefinitionId good in w.Roster.StationGoods)
        {
            _stations.Add(HasEnoughOf(w, good) || LeavesInPeace(w, good) ? null : w.FindBestOperationalStationWithDeposits(good));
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
