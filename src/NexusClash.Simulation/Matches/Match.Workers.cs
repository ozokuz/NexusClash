using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Worker Orders: Assign to Station (gather from Deposits in the Station's range, unload, repeat),
/// Deliver Cargo, Build, and melee attacks. Cargo is never thrown away: a Worker that loses its
/// Station keeps it. Every target is named by entity id and checked again each tick.
/// </summary>
public sealed partial class Match
{
    private const float WorkerStopDistance = 0.25f;
    private const float MeleeStopDistance = 0.2f;
    private const float RepathSeconds = 0.35f;

    /// <summary>Assigns Worker <paramref name="robot"/> to Resource Station <paramref name="station"/>; its cargo goes to a matching Station first.</summary>
    public WorkerOrderRejection AssignWorker(EntityId robot, EntityId station)
    {
        WorkerOrderRejection rejection = ValidateStationOrder(robot, station, requireCargo: false,
            out RobotState? worker, out RawResourceType stationGood, out bool inReach, out Vector3 point, out Vector3[]? path);
        if (rejection != WorkerOrderRejection.None)
        {
            return rejection;
        }

        WorkerJob job = worker!.Worker!;
        if (job.HasCargo)
        {
            EntityId cargoStation = station;
            if (job.CargoType != stationGood
                && !TryFindClosestCargoStation(worker, job.CargoType, out cargoStation, out inReach, out point, out path))
            {
                return WorkerOrderRejection.NoCargoStation;
            }

            ClearWorkerOrder(worker);
            job.StationAfterUnload = cargoStation == station ? EntityId.None : station;
            BeginStationTrip(worker, cargoStation, inReach, point, path);
            return WorkerOrderRejection.None;
        }

        if (!TryFindReachableDeposit(worker, GetBuilding(station), stationGood, out EntityId deposit, out Vector3 depositPoint, out Vector3[]? depositPath))
        {
            return WorkerOrderRejection.NoReachableDeposit;
        }

        ClearWorkerOrder(worker);
        job.Station = station;
        job.Deposit = deposit;
        job.State = WorkerState.MovingToDeposit;
        worker.Mover.TryMoveToValidated(this, depositPoint, depositPath, WorkerStopDistance);
        return WorkerOrderRejection.None;
    }

    /// <summary>Sends Worker <paramref name="robot"/> to unload its cargo at <paramref name="station"/> once, then stand.</summary>
    public WorkerOrderRejection DeliverCargo(EntityId robot, EntityId station)
    {
        WorkerOrderRejection rejection = ValidateStationOrder(robot, station, requireCargo: true,
            out RobotState? worker, out _, out bool inReach, out Vector3 point, out Vector3[]? path);
        if (rejection != WorkerOrderRejection.None)
        {
            return rejection;
        }

        ClearWorkerOrder(worker!);
        worker!.Worker!.IsOneTimeDelivery = true;
        BeginStationTrip(worker, station, inReach, point, path);
        return WorkerOrderRejection.None;
    }

    /// <summary>Sends Worker <paramref name="robot"/> to build Construction site <paramref name="site"/>.</summary>
    public WorkerOrderRejection Build(EntityId robot, EntityId site)
    {
        if (!_robotsById.TryGetValue(robot, out RobotState? worker) || !worker.IsAlive || worker.Worker == null)
        {
            return WorkerOrderRejection.NotAWorker;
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
        bool inReach = IsWithinReach(worker, ClosestEdgePoint(building.Position, building.Footprint, worker.Position), reach);
        if (!inReach && !TryFindInteractionPoint(worker, building.Position, building.Footprint, reach, out point, out path))
        {
            return WorkerOrderRejection.ConstructionSiteUnreachable;
        }

        ClearWorkerOrder(worker);
        WorkerJob job = worker.Worker;
        job.ConstructionSite = site;
        AssignBuilder(site, worker.Id);
        if (inReach)
        {
            worker.Mover.Stop(this);
            job.State = WorkerState.Building;
        }
        else
        {
            job.State = WorkerState.MovingToConstructionSite;
            worker.Mover.TryMoveToValidated(this, point, path, WorkerStopDistance);
        }

        return WorkerOrderRejection.None;
    }

    /// <summary>Sends Worker <paramref name="robot"/> to attack Robot or building <paramref name="target"/> in melee.</summary>
    public WorkerOrderRejection WorkerAttack(EntityId robot, EntityId target, bool matchEnded = false)
    {
        if (!_robotsById.TryGetValue(robot, out RobotState? worker) || !worker.IsAlive || worker.Worker == null)
        {
            return WorkerOrderRejection.NotAWorker;
        }

        if (matchEnded)
        {
            return WorkerOrderRejection.MatchEnded;
        }

        if (!TryGetTarget(target, out TargetShape shape))
        {
            return WorkerOrderRejection.InvalidTarget;
        }

        if (MatchFormats.AreAllies(Settings.Format, shape.Side, worker.Side))
        {
            return WorkerOrderRejection.FriendlyTarget;
        }

        if (NodeQueries != null && !NodeQueries.CanTarget(worker.Side, target))
        {
            return WorkerOrderRejection.TargetNotVisible;
        }

        float meleeRange = MeleeRangeOf(worker);
        Vector3 point = worker.Position;
        Vector3[]? path = null;
        bool inRange = shape.DistanceToEdge(worker.Position) <= meleeRange + 0.15f;
        if (!inRange && !TryFindAttackPoint(worker, shape, meleeRange, out point, out path))
        {
            return WorkerOrderRejection.TargetUnreachable;
        }

        ClearWorkerOrder(worker);
        worker.Worker.AttackTarget = target;
        worker.Worker.State = WorkerState.Attacking;
        if (inRange)
        {
            worker.Mover.Stop(this);
        }
        else
        {
            worker.Mover.TryMoveToValidated(this, point, path, MeleeStopDistance);
        }

        return WorkerOrderRejection.None;
    }

    /// <summary>Drops Worker <paramref name="robot"/>'s Order, keeping its cargo.</summary>
    public void CancelWorkerOrder(EntityId robot)
    {
        if (_robotsById.TryGetValue(robot, out RobotState? worker) && worker.Worker != null)
        {
            ClearWorkerOrder(worker);
        }
    }

    /// <summary>
    /// Runs one step of Worker <paramref name="robot"/>'s Order alone, <paramref name="seconds"/> long
    /// (a tick by default); <see cref="TickRobot"/> runs it in the Side phase. Tests and staging step
    /// one Worker with it.
    /// </summary>
    public void TickWorker(EntityId robot, bool matchEnded, float seconds = TickRate.TickSeconds)
    {
        if (_robotsById.TryGetValue(robot, out RobotState? worker) && worker.IsAlive && worker.Worker != null)
        {
            TickWorker(worker, matchEnded, seconds);
        }
    }

    /// <summary>True when Robot <paramref name="robot"/> is in reach of <paramref name="site"/> and building it.</summary>
    public bool IsActivelyBuilding(EntityId robot, EntityId site)
    {
        return _robotsById.TryGetValue(robot, out RobotState? worker) && worker.IsAlive && worker.Worker != null
            && _buildingsById.TryGetValue(site, out BuildingState? building)
            && building.IsAlive && building.IsUnderConstruction && building.Side == worker.Side
            && worker.Worker.State == WorkerState.Building && worker.Worker.ConstructionSite == site
            && IsWithinReach(worker, ClosestEdgePoint(building.Position, building.Footprint, worker.Position), InteractionReachOf(worker));
    }

    /// <summary>The Good a Resource Station takes; false for any other building.</summary>
    public bool TryGetStationGood(EntityId building, out RawResourceType good)
    {
        good = RawResourceType.Wood;
        return _buildingsById.TryGetValue(building, out BuildingState? state) && TryGetStationGood(state, out good);
    }

    /// <summary>Drops the Worker's Order and lets go of its Station and Construction site; its cargo stays.</summary>
    private void ClearWorkerOrder(RobotState worker)
    {
        WorkerJob job = worker.Worker!;
        ReleaseConstructionSite(worker);
        job.Station = EntityId.None;
        job.StationAfterUnload = EntityId.None;
        job.Deposit = EntityId.None;
        job.IsOneTimeDelivery = false;
        job.AttackTarget = EntityId.None;
        job.State = WorkerState.Idle;
        job.GatherUnitTimer = 0f;
        job.UnloadTimer = 0f;
    }

    private void ReleaseConstructionSite(RobotState worker)
    {
        WorkerJob job = worker.Worker!;
        if (!job.ConstructionSite.IsNone)
        {
            ReleaseBuilder(job.ConstructionSite, worker.Id);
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
        if (!_robotsById.TryGetValue(robot, out worker) || !worker.IsAlive || worker.Worker == null)
        {
            return WorkerOrderRejection.NotAWorker;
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
            if (worker.Worker.CargoAmount <= 0)
            {
                return WorkerOrderRejection.NoCargo;
            }

            if (worker.Worker.CargoType != stationGood)
            {
                return WorkerOrderRejection.CargoMismatch;
            }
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
            if (deposit.IsDepleted || deposit.Good != good || (NodeQueries != null && !NodeQueries.IsDepositVisible(deposit.Id)))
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

    private float MeleeRangeOf(RobotState robot) => SimMath.Max(0.5f, Definitions.GetRobot(robot.Definition).AttackRange);

    private static bool IsWithinReach(RobotState robot, Vector3 closestEdgePoint, float reach)
    {
        float dx = robot.Position.X - closestEdgePoint.X;
        float dz = robot.Position.Z - closestEdgePoint.Z;
        return dx * dx + dz * dz <= (reach + 0.15f) * (reach + 0.15f);
    }
}
