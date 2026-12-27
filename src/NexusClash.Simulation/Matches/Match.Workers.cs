using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Gathering and Build Orders: Assign to Station (gather from Deposits in the Station's range, unload,
/// repeat) and Deliver Cargo for Units that can gather, Build for those that can build. Cargo is
/// never thrown away: a Unit that loses its Station keeps it. Every target is named by entity id
/// and checked again each tick.
/// </summary>
public sealed partial class Match
{
    /// <summary>Assigns Worker <paramref name="unit"/> to Resource Station <paramref name="station"/>; its cargo goes to a matching Station first.</summary>
    private WorkerOrderRejection AssignWorker(EntityId unit, EntityId station)
    {
        WorkerOrderRejection rejection = ValidateStationOrder(unit, station, requireCargo: false,
            out UnitState? worker, out DefinitionId stationGood, out bool inReach, out Vector3 point, out Vector3[]? path);
        if (rejection != WorkerOrderRejection.None)
        {
            return rejection;
        }

        GatheringState job = worker!.Gathering!;
        if (job.HasCargo && _stores != null)
        {
            // It unloads at the nearest place that takes it, whatever it is, then gathers.
            ClearOrders(worker);
            job.Station = station;
            StartMovingToStation(worker);
            return WorkerOrderRejection.None;
        }

        if (job.HasCargo)
        {
            EntityId cargoStation = station;
            if (job.CargoType != stationGood
                && !TryFindClosestCargoStation(worker, job.CargoType, out cargoStation, out inReach, out point, out path))
            {
                return WorkerOrderRejection.NoCargoStation;
            }

            ClearOrders(worker);
            job.StationAfterUnload = cargoStation == station ? EntityId.None : station;
            BeginStationTrip(worker, cargoStation, inReach, point, path);
            return WorkerOrderRejection.None;
        }

        if (!TryFindReachableDeposit(worker, GetBuilding(station), out EntityId deposit, out Vector3 depositPoint, out Vector3[]? depositPath))
        {
            return WorkerOrderRejection.NoReachableDeposit;
        }

        ClearOrders(worker);
        job.Station = station;
        job.Deposit = deposit;
        job.Phase = GatheringPhase.MovingToDeposit;
        worker.Mover.TryMoveToValidated(this, depositPoint, depositPath, Definitions.Rules.WorkerStopDistance);
        return WorkerOrderRejection.None;
    }

    /// <summary>Sends Worker <paramref name="unit"/> to unload its cargo at <paramref name="station"/> once, then stand.</summary>
    private WorkerOrderRejection DeliverCargo(EntityId unit, EntityId station)
    {
        if (_unitsById.TryGetValue(unit, out UnitState? thief) && thief is { IsAlive: true, Stealing: StealingState theft })
        {
            return DeliverStolen(thief, theft, station);
        }

        if (_stores is LocalStores stores)
        {
            return DeliverToStore(stores, unit, station);
        }

        WorkerOrderRejection rejection = ValidateStationOrder(unit, station, requireCargo: true,
            out UnitState? worker, out _, out bool inReach, out Vector3 point, out Vector3[]? path);
        if (rejection != WorkerOrderRejection.None)
        {
            return rejection;
        }

        ClearOrders(worker!);
        worker!.Gathering!.IsOneTimeDelivery = true;
        BeginStationTrip(worker, station, inReach, point, path);
        return WorkerOrderRejection.None;
    }

    /// <summary>Sends Worker <paramref name="unit"/> to build Construction site <paramref name="site"/>, or with <paramref name="repairHpPerSecond"/> to repair it when it is a finished building.</summary>
    private WorkerOrderRejection Build(EntityId unit, EntityId site, float repairHpPerSecond = 0f)
    {
        if (!_unitsById.TryGetValue(unit, out UnitState? worker) || !worker.IsAlive || worker.Builder == null)
        {
            return WorkerOrderRejection.CannotBuild;
        }

        if (!_buildingsById.TryGetValue(site, out BuildingState? building) || !building.IsAlive)
        {
            return WorkerOrderRejection.InvalidConstructionSite;
        }

        // Only a Hero's call sends a Side's Workers to an ally's building.
        if (building.Side != worker.Side && (repairHpPerSecond <= 0f || !AreAllies(building.Side, worker.Side)))
        {
            return WorkerOrderRejection.EnemyConstructionSite;
        }

        if (!NeedsBuilder(building, repairHpPerSecond))
        {
            return WorkerOrderRejection.AlreadyComplete;
        }

        float reach = InteractionReachOf(worker);
        Vector3 point = worker.Position;
        Vector3[]? path = null;
        bool inReach = IsInBuildReach(worker, building);
        if (!inReach && !TryFindInteractionPoint(worker, building.Position, building.Footprint, reach, out point, out path))
        {
            return WorkerOrderRejection.ConstructionSiteUnreachable;
        }

        ClearOrders(worker);
        BuilderState job = worker.Builder;
        job.ConstructionSite = site;
        job.RepairHpPerSecond = repairHpPerSecond;
        AssignBuilder(site, worker.Id);
        if (inReach)
        {
            worker.Mover.Stop(this);
            job.Phase = BuilderPhase.Building;
        }
        else
        {
            job.Phase = BuilderPhase.MovingToConstructionSite;
            worker.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
        }

        return WorkerOrderRejection.None;
    }

    /// <summary>True when <paramref name="building"/> is there to work on: a Construction site, or a damaged building for one that repairs.</summary>
    private static bool NeedsBuilder(BuildingState building, float repairHpPerSecond) =>
        building.IsAlive && (building.IsUnderConstruction || (repairHpPerSecond > 0f && building.IsDamaged && !building.IsDeconstructing && !building.RunsCranked));

    /// <summary>How many Workers stand at Construction site <paramref name="site"/> building it now.</summary>
    internal int CountActiveBuilders(EntityId site) =>
        _buildingsById.TryGetValue(site, out BuildingState? state) ? CountActiveBuilders(state) : 0;

    private int CountActiveBuilders(BuildingState site)
    {
        int active = 0;
        foreach (EntityId unit in site.Builders)
        {
            if (IsActivelyBuilding(unit, site.Id))
            {
                active++;
            }
        }

        return active;
    }

    /// <summary>True when Unit <paramref name="unit"/> is in reach of <paramref name="site"/> and building it.</summary>
    internal bool IsActivelyBuilding(EntityId unit, EntityId site)
    {
        return _unitsById.TryGetValue(unit, out UnitState? worker) && worker.IsAlive && worker.CanWork && worker.Builder != null
            && _buildingsById.TryGetValue(site, out BuildingState? building)
            && building.IsAlive && building.IsUnderConstruction && AreAllies(building.Side, worker.Side)
            && worker.Builder.Phase == BuilderPhase.Building && worker.Builder.ConstructionSite == site
            && IsInBuildReach(worker, building);
    }

    /// <summary>
    /// True when Worker <paramref name="worker"/> can build <paramref name="site"/> from where it
    /// stands: in reach of its edge, and not on its footprint, which it must step off first (#54).
    /// </summary>
    private bool IsInBuildReach(UnitState worker, BuildingState site) =>
        IsWithinReach(worker, ClosestEdgePoint(site.Position, site.Footprint, worker.Position), InteractionReachOf(worker))
        && !(site.IsSolid && IsOnFootprint(worker, SiteArea.Of(site, 0f)));

    /// <summary>The Good a Resource Station takes; false for any other building.</summary>
    internal bool TryGetStationGood(EntityId building, out DefinitionId good)
    {
        good = default;
        return _buildingsById.TryGetValue(building, out BuildingState? state) && TryGetStationGood(state, out good);
    }

    /// <summary>Drops whatever Order <paramref name="unit"/> has, in every part, before it takes another; its cargo and Ammo stay.</summary>
    private void ClearOrders(UnitState unit)
    {
        ClearWork(unit);
        unit.Weapon?.ClearOrder();
        unit.Hero?.StopStripping();
    }

    /// <summary>Drops the Unit's gathering, Build, Steal, Retrain or Crew Order and lets go of its Station and Construction site; its cargo stays.</summary>
    private void ClearWork(UnitState unit)
    {
        ReleaseConstructionSite(unit);
        _stores?.Release(unit.Id);
        DropStakeErrand(unit.Id);
        _roads?.EndJob(unit.Id);
        LetCartGo(unit);
        _fleet?.EndEscort(unit.Id);
        DropWheelJob(unit.Id);
        DropRobotErrand(unit);
        DropLaboratory(unit);
        StopCharging(unit);
        StopGettingAir(unit);
        LeaveRace(unit.Id);
        DropDelivery(unit.Id);
        DropPost(unit.Id);
        DropFetch(unit.Id);
        DropEnvoy(unit.Id);
        DropGladeErrand(unit.Id);
        DropSurvey(unit.Id);
        DropBurden(unit.Id);
        unit.Retraining = null;
        unit.Crewing = EntityId.None;
        unit.NeedTrip = null;
        unit.Refuge = null;
        if (unit.Hurt is HurtState hurt)
        {
            unit.TakeBed(EntityId.None);
        }

        unit.Escort?.End();
        unit.Stealing?.End();
        if (unit.Gathering is not GatheringState job)
        {
            return;
        }

        job.Station = EntityId.None;
        job.StationAfterUnload = EntityId.None;
        job.Deposit = EntityId.None;
        job.Pile = EntityId.None;
        job.PileGround = Vector3.Zero;
        job.IsOneTimeDelivery = false;
        job.Phase = GatheringPhase.Idle;
        job.GatherUnitTimer = 0f;
        job.UnloadTimer = 0f;
    }

    private void ReleaseConstructionSite(UnitState unit)
    {
        if (unit.Builder is not BuilderState job)
        {
            return;
        }

        job.Phase = BuilderPhase.Idle;
        job.RepairHpPerSecond = 0f;
        if (!job.ConstructionSite.IsNone)
        {
            ReleaseBuilder(job.ConstructionSite, unit.Id);
            job.ConstructionSite = EntityId.None;
        }
    }

    private WorkerOrderRejection ValidateStationOrder(
        EntityId unit,
        EntityId station,
        bool requireCargo,
        out UnitState? worker,
        out DefinitionId stationGood,
        out bool inReach,
        out Vector3 point,
        out Vector3[]? path)
    {
        stationGood = default;
        inReach = false;
        point = Vector3.Zero;
        path = null;
        if (!_unitsById.TryGetValue(unit, out worker) || !worker.IsAlive || worker.Gathering == null)
        {
            return WorkerOrderRejection.CannotGather;
        }

        if (!_buildingsById.TryGetValue(station, out BuildingState? building) || !building.IsAlive)
        {
            return WorkerOrderRejection.InvalidStation;
        }

        if (building.Side != worker.Side)
        {
            return WorkerOrderRejection.EnemyStation;
        }

        bool isStation = TryGetStationGood(building, out stationGood);
        if (requireCargo && Definitions.GetBuilding(building.Definition).DeliveryGood is DefinitionId delivered
            && (!isStation || worker.Gathering.CargoType == delivered))
        {
            stationGood = delivered;
        }
        else if (!isStation)
        {
            return WorkerOrderRejection.NotAStation;
        }

        if (building.IsUnderConstruction)
        {
            return WorkerOrderRejection.StationUnderConstruction;
        }

        if (requireCargo)
        {
            if (worker.Gathering.CargoAmount <= 0)
            {
                return WorkerOrderRejection.NoCargo;
            }

            if (worker.Gathering.CargoType != stationGood)
            {
                return WorkerOrderRejection.CargoMismatch;
            }
        }
        else if (!Definitions.GetUnit(worker.Definition).Gathering!.Gathers(stationGood))
        {
            return WorkerOrderRejection.CannotGatherGood;
        }

        return TryFindStationApproach(worker, building, out inReach, out point, out path)
            ? WorkerOrderRejection.None
            : WorkerOrderRejection.StationUnreachable;
    }

    private bool TryFindClosestCargoStation(
        UnitState worker,
        DefinitionId? cargoType,
        out EntityId station,
        out bool inReach,
        out Vector3 point,
        out Vector3[]? path)
    {
        station = EntityId.None;
        inReach = false;
        point = Vector3.Zero;
        path = null;
        float closest = float.PositiveInfinity;
        foreach (BuildingState candidate in _buildings)
        {
            if (candidate.Side != worker.Side || !candidate.IsOperational || !TakesDeliveryOf(candidate, cargoType))
            {
                continue;
            }

            float distance = DistanceToEdge(candidate, worker.Position);
            if (distance >= closest
                || !TryFindStationApproach(worker, candidate, out bool candidateInReach, out Vector3 candidatePoint, out Vector3[]? candidatePath))
            {
                continue;
            }

            closest = distance;
            station = candidate.Id;
            inReach = candidateInReach;
            point = candidatePoint;
            path = candidatePath;
        }

        return !station.IsNone;
    }

    private bool TryFindStationApproach(UnitState worker, BuildingState station, out bool inReach, out Vector3 point, out Vector3[]? path)
    {
        float reach = InteractionReachOf(worker);
        point = worker.Position;
        path = null;
        inReach = IsWithinReach(worker, ClosestEdgePoint(station.Position, station.Footprint, point), reach);
        return inReach || TryFindInteractionPoint(worker, station.Position, station.Footprint, reach, out point, out path);
    }

    /// <summary>The nearest reachable Deposit the Station gathers at within its range.</summary>
    private bool TryFindReachableDeposit(
        UnitState worker,
        BuildingState station,
        out EntityId chosen,
        out Vector3 point,
        out Vector3[]? path)
    {
        chosen = EntityId.None;
        point = Vector3.Zero;
        path = null;
        BuildingRecord record = Definitions.GetBuilding(station.Definition);
        float maxRange = Definitions.Rules.ResourceStationDepositRange;
        float maxRangeSquared = maxRange * maxRange;
        Vector3 stationPosition = station.Position;
        Vector3 unitPosition = worker.Position;

        List<DepositState> candidates = new();
        foreach (DepositState deposit in _deposits.Near(stationPosition, maxRange))
        {
            if (deposit.IsLeftAlone || !IsGatherableBy(worker.Side, deposit) || !record.GathersAt(deposit.Good))
            {
                continue;
            }

            float dx = deposit.Position.X - stationPosition.X;
            float dz = deposit.Position.Z - stationPosition.Z;
            if (dx * dx + dz * dz <= maxRangeSquared)
            {
                candidates.Add(deposit);
            }
        }

        // A stable sort, so equally near Deposits keep entity-id order. Empty ones come last, for those who can go on there.
        candidates.Sort((a, b) =>
        {
            if (a.IsDepleted != b.IsDepleted)
            {
                return a.IsDepleted ? 1 : -1;
            }

            int byDistance = SimMath.LengthSquared(a.Position - unitPosition).CompareTo(SimMath.LengthSquared(b.Position - unitPosition));
            return byDistance != 0 ? byDistance : a.Id.CompareTo(b.Id);
        });

        float reach = InteractionReachOf(worker);
        foreach (DepositState candidate in candidates)
        {
            if (TryFindInteractionPoint(worker, candidate.Position, Settings.DepositFootprint, reach, out point, out path))
            {
                chosen = candidate.Id;
                return true;
            }
        }

        return false;
    }

    /// <summary>The Station's still standing: finished and not removed; one being Deconstructed or broken still stands until it is gone.</summary>
    private bool IsStationStanding(EntityId station) =>
        _buildingsById.TryGetValue(station, out BuildingState? building) && (building.IsOperational || (building.IsAlive && (building.IsDeconstructing || building.Conditions.IsBroken)));

    private bool TryGetLiveDeposit(SideId side, EntityId id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out DepositState? deposit)
    {
        return _deposits.TryGet(id, out deposit) && IsGatherableBy(side, deposit);
    }

    private bool TryGetStationGood(BuildingState building, out DefinitionId good)
    {
        DefinitionId? stationGood = Definitions.GetBuilding(building.Definition).StationGood;
        good = stationGood.GetValueOrDefault();
        return stationGood.HasValue;
    }

    private float InteractionReachOf(UnitState unit) => Definitions.GetUnit(unit.Definition).InteractionReach;

    private static bool IsWithinReach(UnitState unit, Vector3 closestEdgePoint, float reach)
    {
        float dx = unit.Position.X - closestEdgePoint.X;
        float dz = unit.Position.Z - closestEdgePoint.Z;
        return dx * dx + dz * dz <= (reach + 0.15f) * (reach + 0.15f);
    }
}
