using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Gathering and Build Orders: Assign to Station (gather from Deposits in the Station's range, unload,
/// repeat) and Deliver Cargo for Robots that can gather, Build for those that can build. Cargo is
/// never thrown away: a Robot that loses its Station keeps it. Every target is named by entity id
/// and checked again each tick.
/// </summary>
public sealed partial class Match
{
    /// <summary>Assigns Worker <paramref name="robot"/> to Resource Station <paramref name="station"/>; its cargo goes to a matching Station first.</summary>
    private WorkerOrderRejection AssignWorker(EntityId robot, EntityId station)
    {
        WorkerOrderRejection rejection = ValidateStationOrder(robot, station, requireCargo: false,
            out RobotState? worker, out RawResourceType stationGood, out bool inReach, out Vector3 point, out Vector3[]? path);
        if (rejection != WorkerOrderRejection.None)
        {
            return rejection;
        }

        GatheringState job = worker!.Gathering!;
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

        if (!TryFindReachableDeposit(worker, GetBuilding(station), stationGood, out EntityId deposit, out Vector3 depositPoint, out Vector3[]? depositPath))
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

    /// <summary>Sends Worker <paramref name="robot"/> to unload its cargo at <paramref name="station"/> once, then stand.</summary>
    private WorkerOrderRejection DeliverCargo(EntityId robot, EntityId station)
    {
        WorkerOrderRejection rejection = ValidateStationOrder(robot, station, requireCargo: true,
            out RobotState? worker, out _, out bool inReach, out Vector3 point, out Vector3[]? path);
        if (rejection != WorkerOrderRejection.None)
        {
            return rejection;
        }

        ClearOrders(worker!);
        worker!.Gathering!.IsOneTimeDelivery = true;
        BeginStationTrip(worker, station, inReach, point, path);
        return WorkerOrderRejection.None;
    }

    /// <summary>Sends Worker <paramref name="robot"/> to build Construction site <paramref name="site"/>.</summary>
    private WorkerOrderRejection Build(EntityId robot, EntityId site)
    {
        if (!_robotsById.TryGetValue(robot, out RobotState? worker) || !worker.IsAlive || worker.Builder == null)
        {
            return WorkerOrderRejection.CannotBuild;
        }

        if (!_buildingsById.TryGetValue(site, out BuildingState? building) || !building.IsAlive)
        {
            return WorkerOrderRejection.InvalidConstructionSite;
        }

        if (building.Side != worker.Side)
        {
            return WorkerOrderRejection.EnemyConstructionSite;
        }

        if (!building.IsUnderConstruction)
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

    /// <summary>True when Robot <paramref name="robot"/> is in reach of <paramref name="site"/> and building it.</summary>
    internal bool IsActivelyBuilding(EntityId robot, EntityId site)
    {
        return _robotsById.TryGetValue(robot, out RobotState? worker) && worker.IsAlive && worker.Builder != null
            && _buildingsById.TryGetValue(site, out BuildingState? building)
            && building.IsAlive && building.IsUnderConstruction && building.Side == worker.Side
            && worker.Builder.Phase == BuilderPhase.Building && worker.Builder.ConstructionSite == site
            && IsInBuildReach(worker, building);
    }

    /// <summary>
    /// True when Worker <paramref name="worker"/> can build <paramref name="site"/> from where it
    /// stands: in reach of its edge, and not on its footprint, which it must step off first (#54).
    /// </summary>
    private bool IsInBuildReach(RobotState worker, BuildingState site) =>
        IsWithinReach(worker, ClosestEdgePoint(site.Position, site.Footprint, worker.Position), InteractionReachOf(worker))
        && !IsOnFootprint(worker, SiteArea.Of(site, 0f));

    /// <summary>The Good a Resource Station takes; false for any other building.</summary>
    internal bool TryGetStationGood(EntityId building, out RawResourceType good)
    {
        good = RawResourceType.Wood;
        return _buildingsById.TryGetValue(building, out BuildingState? state) && TryGetStationGood(state, out good);
    }

    /// <summary>Drops whatever Order <paramref name="robot"/> has, in every part, before it takes another; its cargo and Ammo stay.</summary>
    private void ClearOrders(RobotState robot)
    {
        ClearWork(robot);
        robot.Weapon?.ClearOrder();
    }

    /// <summary>Drops the Robot's gathering or Build Order and lets go of its Station and Construction site; its cargo stays.</summary>
    private void ClearWork(RobotState robot)
    {
        ReleaseConstructionSite(robot);
        if (robot.Gathering is not GatheringState job)
        {
            return;
        }

        job.Station = EntityId.None;
        job.StationAfterUnload = EntityId.None;
        job.Deposit = EntityId.None;
        job.IsOneTimeDelivery = false;
        job.Phase = GatheringPhase.Idle;
        job.GatherUnitTimer = 0f;
        job.UnloadTimer = 0f;
    }

    private void ReleaseConstructionSite(RobotState robot)
    {
        if (robot.Builder is not BuilderState job)
        {
            return;
        }

        job.Phase = BuilderPhase.Idle;
        if (!job.ConstructionSite.IsNone)
        {
            ReleaseBuilder(job.ConstructionSite, robot.Id);
            job.ConstructionSite = EntityId.None;
        }
    }

    private WorkerOrderRejection ValidateStationOrder(
        EntityId robot,
        EntityId station,
        bool requireCargo,
        out RobotState? worker,
        out RawResourceType stationGood,
        out bool inReach,
        out Vector3 point,
        out Vector3[]? path)
    {
        stationGood = RawResourceType.Wood;
        inReach = false;
        point = Vector3.Zero;
        path = null;
        if (!_robotsById.TryGetValue(robot, out worker) || !worker.IsAlive || worker.Gathering == null)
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

        if (!TryGetStationGood(building, out stationGood))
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
        else if (!Definitions.GetRobot(worker.Definition).Gathering!.Gathers(stationGood.ToGoodId()))
        {
            return WorkerOrderRejection.CannotGatherGood;
        }

        return TryFindStationApproach(worker, building, out inReach, out point, out path)
            ? WorkerOrderRejection.None
            : WorkerOrderRejection.StationUnreachable;
    }

    private bool TryFindClosestCargoStation(
        RobotState worker,
        RawResourceType cargoType,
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
            if (candidate.Side != worker.Side || !candidate.IsOperational
                || !TryGetStationGood(candidate, out RawResourceType good) || good != cargoType)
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

    private bool TryFindStationApproach(RobotState worker, BuildingState station, out bool inReach, out Vector3 point, out Vector3[]? path)
    {
        float reach = InteractionReachOf(worker);
        point = worker.Position;
        path = null;
        inReach = IsWithinReach(worker, ClosestEdgePoint(station.Position, station.Footprint, point), reach);
        return inReach || TryFindInteractionPoint(worker, station.Position, station.Footprint, reach, out point, out path);
    }

    /// <summary>The nearest reachable Deposit of <paramref name="good"/> within the Station's range that the Side knows of.</summary>
    private bool TryFindReachableDeposit(
        RobotState worker,
        BuildingState station,
        RawResourceType good,
        out EntityId chosen,
        out Vector3 point,
        out Vector3[]? path)
    {
        chosen = EntityId.None;
        point = Vector3.Zero;
        path = null;
        float maxRange = Definitions.Rules.ResourceStationDepositRange;
        float maxRangeSquared = maxRange * maxRange;
        Vector3 stationPosition = station.Position;
        Vector3 robotPosition = worker.Position;

        List<DepositState> candidates = new();
        foreach (DepositState deposit in _deposits)
        {
            if (deposit.IsDepleted || deposit.Good != good)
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

        // A stable sort, so equally near Deposits keep entity-id order.
        candidates.Sort((a, b) =>
        {
            int byDistance = SimMath.LengthSquared(a.Position - robotPosition).CompareTo(SimMath.LengthSquared(b.Position - robotPosition));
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

    /// <summary>The Station's still standing: finished and not removed; one being Deconstructed still stands until it is gone.</summary>
    private bool IsStationStanding(EntityId station) =>
        _buildingsById.TryGetValue(station, out BuildingState? building) && (building.IsOperational || (building.IsAlive && building.IsDeconstructing));

    private bool TryGetLiveDeposit(EntityId id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out DepositState? deposit)
    {
        return _depositsById.TryGetValue(id, out deposit) && !deposit.IsDepleted;
    }

    private bool TryGetStationGood(BuildingState building, out RawResourceType good)
    {
        good = RawResourceType.Wood;
        DefinitionId? stationGood = Definitions.GetBuilding(building.Definition).StationGood;
        if (stationGood is not DefinitionId id)
        {
            return false;
        }

        switch (id.Value)
        {
            case "wood": good = RawResourceType.Wood; return true;
            case "ore": good = RawResourceType.Ore; return true;
            case "crystal": good = RawResourceType.Crystal; return true;
            default: return false;
        }
    }

    private float InteractionReachOf(RobotState robot) => Definitions.GetRobot(robot.Definition).InteractionReach;

    private static bool IsWithinReach(RobotState robot, Vector3 closestEdgePoint, float reach)
    {
        float dx = robot.Position.X - closestEdgePoint.X;
        float dz = robot.Position.Z - closestEdgePoint.Z;
        return dx * dx + dz * dz <= (reach + 0.15f) * (reach + 0.15f);
    }
}
