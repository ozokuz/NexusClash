using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Worker state machine, one step per tick: moving to and gathering at a Deposit, returning
/// and unloading at its Station, moving to and building a Construction site, and melee attacks.
/// </summary>
public sealed partial class Match
{
    private void TickWorker(RobotState worker, bool matchEnded, float dt = TickRate.TickSeconds)
    {
        if (matchEnded)
        {
            return;
        }

        WorkerJob job = worker.Worker!;
        if (job.MeleeCooldown > 0f)
        {
            job.MeleeCooldown = SimMath.Max(0f, job.MeleeCooldown - dt);
        }

        if (job.RepathCooldown > 0f)
        {
            job.RepathCooldown -= dt;
        }

        switch (job.State)
        {
            case WorkerState.MovingToDeposit: TickMovingToDeposit(worker); break;
            case WorkerState.Gathering: TickGathering(worker, dt); break;
            case WorkerState.MovingToStation: TickMovingToStation(worker); break;
            case WorkerState.Unloading: TickUnloading(worker, dt); break;
            case WorkerState.MovingToConstructionSite: TickMovingToConstructionSite(worker); break;
            case WorkerState.Building: TickBuildingSite(worker); break;
            case WorkerState.Attacking: TickAttacking(worker); break;
        }
    }

    private void TickMovingToDeposit(RobotState worker)
    {
        WorkerJob job = worker.Worker!;
        if (!IsStationStanding(job.Station))
        {
            HandleStationLost(worker);
            return;
        }

        if (!TryGetLiveDeposit(job.Deposit, out DepositState? deposit))
        {
            RecoverAfterDepositUnavailable(worker);
            return;
        }

        float reach = InteractionReachOf(worker);
        if (IsWithinReach(worker, ClosestEdgePoint(deposit.Position, Settings.DepositFootprint, worker.Position), reach))
        {
            worker.Mover.Stop(this);
            job.State = WorkerState.Gathering;
            job.GatherUnitTimer = 0f;
            return;
        }

        if (!worker.Mover.IsMoving && job.RepathCooldown <= 0f)
        {
            job.RepathCooldown = RepathSeconds;
            if (TryFindInteractionPoint(worker, deposit.Position, Settings.DepositFootprint, reach, out Vector3 point, out Vector3[]? path))
            {
                worker.Mover.TryMoveToValidated(this, point, path, WorkerStopDistance);
            }
            else
            {
                RecoverAfterDepositUnavailable(worker);
            }
        }
    }

    private void TickGathering(RobotState worker, float dt)
    {
        WorkerJob job = worker.Worker!;
        if (!IsStationStanding(job.Station))
        {
            HandleStationLost(worker);
            return;
        }

        if (!TryGetLiveDeposit(job.Deposit, out DepositState? deposit))
        {
            RecoverAfterDepositUnavailable(worker);
            return;
        }

        RobotRecord record = Definitions.GetRobot(worker.Definition);
        int capacity = SimMath.Max(1, record.CarryCapacity);
        float secondsPerUnit = SimMath.Max(0.1f, record.FillSeconds) / capacity;

        // Never discard mismatched cargo; stop and keep it.
        if (job.CargoAmount > 0 && job.CargoType != deposit.Good)
        {
            HandleStationLost(worker);
            return;
        }

        job.GatherUnitTimer += dt;
        while (job.GatherUnitTimer >= secondsPerUnit && job.CargoAmount < capacity && !deposit.IsDepleted)
        {
            job.GatherUnitTimer -= secondsPerUnit;
            int extracted = deposit.Extract(1);
            if (extracted <= 0)
            {
                break;
            }

            job.CargoType = deposit.Good;
            job.CargoAmount += extracted;
        }

        if (job.CargoAmount >= capacity)
        {
            StartMovingToStation(worker);
            return;
        }

        if (deposit.IsDepleted)
        {
            if (job.CargoAmount > 0)
            {
                StartMovingToStation(worker);
            }
            else
            {
                MoveToNextDepositOrIdle(worker);
            }
        }
    }

    private void TickMovingToStation(RobotState worker)
    {
        WorkerJob job = worker.Worker!;
        if (!IsStationStanding(job.Station))
        {
            HandleStationLost(worker);
            return;
        }

        BuildingState station = _buildingsById[job.Station];
        float reach = InteractionReachOf(worker);
        if (IsWithinReach(worker, ClosestEdgePoint(station.Position, station.Footprint, worker.Position), reach))
        {
            worker.Mover.Stop(this);
            job.State = WorkerState.Unloading;
            job.UnloadTimer = 0f;
            return;
        }

        if (!worker.Mover.IsMoving && job.RepathCooldown <= 0f)
        {
            job.RepathCooldown = RepathSeconds;
            if (TryFindInteractionPoint(worker, station.Position, station.Footprint, reach, out Vector3 point, out Vector3[]? path))
            {
                worker.Mover.TryMoveToValidated(this, point, path, WorkerStopDistance);
            }
            else if (job.IsOneTimeDelivery || !job.StationAfterUnload.IsNone)
            {
                HandleStationLost(worker);
            }
            else
            {
                worker.Mover.Stop(this);
                job.State = WorkerState.Idle;
            }
        }
    }

    private void TickUnloading(RobotState worker, float dt)
    {
        WorkerJob job = worker.Worker!;
        if (!IsStationStanding(job.Station))
        {
            HandleStationLost(worker);
            return;
        }

        BuildingState station = _buildingsById[job.Station];

        // A Station being Deconstructed takes no deliveries: the Worker waits at it with its cargo.
        if (station.IsDeconstructing)
        {
            return;
        }

        float unloadSeconds = SimMath.Max(0.05f, Definitions.GetRobot(worker.Definition).UnloadSeconds);
        job.UnloadTimer += dt;
        if (job.UnloadTimer < unloadSeconds)
        {
            return;
        }

        if (job.CargoAmount > 0 && TryGetStationGood(station, out RawResourceType stationGood) && job.CargoType == stationGood)
        {
            Goods.Deposit(worker.Side, new GoodsContext(station.Id, station.Position), job.CargoType.ToGoodType(), job.CargoAmount);
            job.CargoAmount = 0;
        }

        job.UnloadTimer = 0f;
        if (job.IsOneTimeDelivery)
        {
            ClearWorkerOrder(worker);
            worker.Mover.Stop(this);
            return;
        }

        if (!job.StationAfterUnload.IsNone)
        {
            EntityId next = job.StationAfterUnload;
            job.StationAfterUnload = EntityId.None;
            if (job.HasCargo || !_buildingsById.TryGetValue(next, out BuildingState? nextStation) || !nextStation.IsOperational)
            {
                HandleStationLost(worker);
                return;
            }

            job.Station = next;
        }

        MoveToNextDepositOrIdle(worker);
    }

    private void BeginStationTrip(RobotState worker, EntityId station, bool inReach, Vector3 point, Vector3[]? path)
    {
        WorkerJob job = worker.Worker!;
        job.Station = station;
        job.State = inReach ? WorkerState.Unloading : WorkerState.MovingToStation;
        if (inReach)
        {
            worker.Mover.Stop(this);
        }
        else
        {
            worker.Mover.TryMoveToValidated(this, point, path, WorkerStopDistance);
        }
    }

    private void StartMovingToStation(RobotState worker)
    {
        WorkerJob job = worker.Worker!;
        if (!IsStationStanding(job.Station))
        {
            HandleStationLost(worker);
            return;
        }

        BuildingState station = _buildingsById[job.Station];
        if (TryFindInteractionPoint(worker, station.Position, station.Footprint, InteractionReachOf(worker), out Vector3 point, out Vector3[]? path))
        {
            job.State = WorkerState.MovingToStation;
            worker.Mover.TryMoveToValidated(this, point, path, WorkerStopDistance);
        }
        else
        {
            worker.Mover.Stop(this);
            job.State = WorkerState.Idle;
        }
    }

    private void RecoverAfterDepositUnavailable(RobotState worker)
    {
        WorkerJob job = worker.Worker!;
        if (_buildingsById.TryGetValue(job.Station, out BuildingState? station)
            && TryGetStationGood(station, out RawResourceType stationGood)
            && job.CargoAmount > 0
            && job.CargoType == stationGood)
        {
            StartMovingToStation(worker);
            return;
        }

        MoveToNextDepositOrIdle(worker);
    }

    private void MoveToNextDepositOrIdle(RobotState worker)
    {
        WorkerJob job = worker.Worker!;
        if (!IsStationStanding(job.Station) || !TryGetStationGood(_buildingsById[job.Station], out RawResourceType stationGood))
        {
            HandleStationLost(worker);
            return;
        }

        if (TryFindReachableDeposit(worker, _buildingsById[job.Station], stationGood, out EntityId deposit, out Vector3 point, out Vector3[]? path))
        {
            job.Deposit = deposit;
            job.State = WorkerState.MovingToDeposit;
            worker.Mover.TryMoveToValidated(this, point, path, WorkerStopDistance);
        }
        else
        {
            job.Deposit = EntityId.None;
            job.State = WorkerState.Idle;
            worker.Mover.Stop(this);
        }
    }

    /// <summary>
    /// Construction site <paramref name="site"/> finished: its builders stand the same tick. (A lost
    /// Station or site is noticed on the Worker's own next tick instead.)
    /// </summary>
    private void ReleaseBuildersOf(EntityId site)
    {
        foreach (RobotState robot in _robots)
        {
            if (robot.IsAlive && robot.Worker != null && robot.Worker.ConstructionSite == site)
            {
                HandleConstructionEnded(robot);
            }
        }
    }

    /// <summary>Gives Worker <paramref name="robot"/> <paramref name="amount"/> cargo of <paramref name="good"/> (staging and tests).</summary>
    public void SetWorkerCargo(EntityId robot, RawResourceType good, int amount)
    {
        if (_robotsById.TryGetValue(robot, out RobotState? worker) && worker.Worker != null)
        {
            worker.Worker.CargoType = good;
            worker.Worker.CargoAmount = SimMath.Max(0, amount);
        }
    }

    private void HandleStationLost(RobotState worker)
    {
        ClearWorkerOrder(worker);
        worker.Mover.Stop(this);
    }

    private void TickMovingToConstructionSite(RobotState worker)
    {
        WorkerJob job = worker.Worker!;
        if (!_buildingsById.TryGetValue(job.ConstructionSite, out BuildingState? site) || !site.IsAlive || !site.IsUnderConstruction)
        {
            HandleConstructionEnded(worker);
            return;
        }

        float reach = InteractionReachOf(worker);
        if (IsWithinReach(worker, ClosestEdgePoint(site.Position, site.Footprint, worker.Position), reach))
        {
            worker.Mover.Stop(this);
            job.State = WorkerState.Building;
            return;
        }

        if (!worker.Mover.IsMoving && job.RepathCooldown <= 0f)
        {
            job.RepathCooldown = RepathSeconds;
            if (TryFindInteractionPoint(worker, site.Position, site.Footprint, reach, out Vector3 point, out Vector3[]? path))
            {
                worker.Mover.TryMoveToValidated(this, point, path, WorkerStopDistance);
            }
            else
            {
                HandleConstructionEnded(worker);
            }
        }
    }

    private void TickBuildingSite(RobotState worker)
    {
        WorkerJob job = worker.Worker!;
        if (!_buildingsById.TryGetValue(job.ConstructionSite, out BuildingState? site) || !site.IsAlive || !site.IsUnderConstruction)
        {
            HandleConstructionEnded(worker);
            return;
        }

        if (!IsWithinReach(worker, ClosestEdgePoint(site.Position, site.Footprint, worker.Position), InteractionReachOf(worker)))
        {
            job.State = WorkerState.MovingToConstructionSite;
            job.RepathCooldown = 0f;
            TickMovingToConstructionSite(worker);
        }
    }

    private void HandleConstructionEnded(RobotState worker)
    {
        WorkerJob job = worker.Worker!;
        ReleaseConstructionSite(worker);
        job.State = WorkerState.Idle;
        worker.Mover.Stop(this);
    }

    private void TickAttacking(RobotState worker)
    {
        if (!TickAttackStep(worker))
        {
            worker.Worker!.AttackTarget = EntityId.None;
            worker.Worker.State = WorkerState.Idle;
            worker.Mover.Stop(this);
        }
    }

    /// <summary>One tick of a melee attack; false when it is over (the target is gone, hidden or out of reach).</summary>
    private bool TickAttackStep(RobotState worker)
    {
        WorkerJob job = worker.Worker!;
        if (!TryGetTarget(job.AttackTarget, out TargetShape target))
        {
            return false;
        }

        if (NodeQueries != null && !NodeQueries.CanTarget(worker.Side, job.AttackTarget))
        {
            return false;
        }

        RobotRecord record = Definitions.GetRobot(worker.Definition);
        float meleeRange = MeleeRangeOf(worker);
        if (target.DistanceToEdge(worker.Position) <= meleeRange + 0.15f)
        {
            if (worker.Mover.IsMoving)
            {
                worker.Mover.Stop(this);
            }

            FaceRobot(worker.Id, target.Center);
            if (job.MeleeCooldown <= 0f)
            {
                job.MeleeCooldown = SimMath.Max(0.05f, record.AttackInterval);
                Damage(job.AttackTarget, SimMath.Max(1, record.WeaponDamage));
                if (!TryGetTarget(job.AttackTarget, out _))
                {
                    return false;
                }
            }

            return true;
        }

        if (!worker.Mover.IsMoving || job.RepathCooldown <= 0f)
        {
            job.RepathCooldown = RepathSeconds;
            if (TryFindAttackPoint(worker, target, meleeRange, out Vector3 point, out Vector3[]? path))
            {
                worker.Mover.TryMoveToValidated(this, point, path, MeleeStopDistance);
            }
            else
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Deals damage to a Robot or building: through the game's node when it has the Robot parts, else directly.</summary>
    private void Damage(EntityId target, int amount)
    {
        if (RobotParts != null)
        {
            RobotParts.DealDamage(target, amount);
        }
        else if (_robotsById.ContainsKey(target))
        {
            DamageRobot(target, amount);
        }
        else
        {
            DamageBuilding(target, amount);
        }
    }
}
