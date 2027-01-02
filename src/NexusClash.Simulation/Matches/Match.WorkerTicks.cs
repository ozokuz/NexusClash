using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The gathering and building state machines, one step per tick: moving to and gathering at a
/// Deposit, returning and unloading at a Station, and moving to and building a Construction site.
/// </summary>
public sealed partial class Match
{
    private void TickWork(UnitState unit)
    {
        if (TickAlong(unit))
        {
            return;
        }

        if (unit.NeedTrip is NeedTrip trip)
        {
            TickNeedTrip(unit, trip);
            return;
        }

        const float dt = TickRate.TickSeconds;
        switch (unit.Gathering?.Phase)
        {
            case GatheringPhase.FetchingGoods or GatheringPhase.BringingGoods when _stores is LocalStores stores: TickCarrying(stores, unit); break;
            case GatheringPhase.MovingToStation or GatheringPhase.Unloading when _stores is LocalStores stores: TickDropOff(stores, unit); break;
            case GatheringPhase.MovingToDeposit when !unit.Gathering.Pile.IsNone: TickMovingToPile(unit); break;
            case GatheringPhase.Gathering when !unit.Gathering.Pile.IsNone: TickGatheringPile(unit, dt); break;
            case GatheringPhase.MovingToDeposit: TickMovingToDeposit(unit); break;
            case GatheringPhase.Gathering: TickGathering(unit, dt); break;
            case GatheringPhase.MovingToStation: TickMovingToStation(unit); break;
            case GatheringPhase.Unloading: TickUnloading(unit, dt); break;
        }

        switch (IsBringingClearedLoad(unit) ? BuilderPhase.Idle : unit.Builder?.Phase)
        {
            case BuilderPhase.MovingToConstructionSite: TickMovingToConstructionSite(unit); break;
            case BuilderPhase.Building: TickBuildingSite(unit); break;
        }

        if (unit.Stealing is { IsUnderWay: true } theft)
        {
            TickStealing(unit, theft);
        }
        else if (unit.Retraining is RetrainState retraining)
        {
            TickRetrainOrder(unit, retraining);
        }
        else if (!unit.Crewing.IsNone)
        {
            TickCrewOrder(unit);
        }
        else if (unit.Refuge is RefugeState refuge)
        {
            TickRefuge(unit, refuge);
        }
        else if (unit.Hurt is { Bed.IsNone: false } hurt)
        {
            TickWayToBed(unit, hurt);
        }
        else if (unit.Protest is ProtestState protest)
        {
            TickProtest(unit, protest);
        }
    }

    private void TickMovingToDeposit(UnitState worker)
    {
        GatheringState job = worker.Gathering!;
        if (!IsStationStanding(job.Station))
        {
            HandleStationLost(worker);
            return;
        }

        if (!TryGetLiveDeposit(worker.Side, job.Deposit, out DepositState? deposit))
        {
            RecoverAfterDepositUnavailable(worker);
            return;
        }

        float reach = InteractionReachOf(worker);
        if (IsWithinReach(worker, ClosestEdgePoint(deposit.Position, deposit.Footprint, worker.Position), reach))
        {
            worker.Mover.Stop(this);
            job.Phase = GatheringPhase.Gathering;
            job.GatherUnitTimer = 0f;
            return;
        }

        if (!worker.Mover.IsMoving && worker.RepathCooldown <= 0f)
        {
            worker.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
            if (TryFindInteractionPoint(worker, deposit.Position, deposit.Footprint, reach, out Vector3 point, out Vector3[]? path))
            {
                worker.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
            }
            else
            {
                RecoverAfterDepositUnavailable(worker);
            }
        }
    }

    private void TickGathering(UnitState worker, float dt)
    {
        GatheringState job = worker.Gathering!;
        if (!IsStationStanding(job.Station))
        {
            HandleStationLost(worker);
            return;
        }

        if (!TryGetLiveDeposit(worker.Side, job.Deposit, out DepositState? deposit))
        {
            RecoverAfterDepositUnavailable(worker);
            return;
        }

        GatheringRecord record = Definitions.GetUnit(worker.Definition).Gathering!;
        int times = TimesOf(_buildingsById[job.Station]);
        int capacity = LoadFrom(job.Station, record);

        DefinitionId good = GoodGatheredAt(job.Station, deposit);
        float secondsPerUnit = SecondsPerUnitAt(deposit, good, record, times, capacity);

        // Never discard mismatched cargo; stop and keep it.
        if (job.CargoAmount > 0 && job.CargoType != good)
        {
            HandleStationLost(worker);
            return;
        }

        // A Station that leaves the Deposit's own Good alone gathers at its usual speed.
        bool wasEmpty = deposit.IsDepleted;
        job.GatherUnitTimer += dt * WorkerSpeedOf(worker) * CardFactorOf(_buildingsById[job.Station]) * WarmthFactorOf(_buildingsById[job.Station]) * (good == deposit.Good ? GatherSpeedAt(deposit) : 1f) * (wasEmpty ? EmptyDepositSpeedOf(worker.Side) : 1f);
        while (job.GatherUnitTimer >= secondsPerUnit && job.CargoAmount < capacity && deposit.IsDepleted == wasEmpty)
        {
            if (good == deposit.Good && !wasEmpty && !deposit.HasSomethingReady)
            {
                // A Steady Deposit sets the pace: the Worker waits for the next one with its own work done.
                job.GatherUnitTimer = secondsPerUnit;
                break;
            }

            int wanted = SimMath.Min(times, capacity - job.CargoAmount);
            int extracted = good == deposit.Good && !wasEmpty ? Extract(deposit, wanted) : wanted;
            NoteDeed(worker.Side, DeedKind.EmptyDeposit, deposit is { IsDepleted: true, PlaceGood: not null } && !wasEmpty ? 1 : 0, good: deposit.Good);

            // One that gives less than was asked for takes only that share of the work, so a Bigger Station gets all a Steady Deposit gives.
            job.GatherUnitTimer -= extracted < wanted ? secondsPerUnit * extracted / wanted : secondsPerUnit;
            if (extracted <= 0)
            {
                break;
            }

            NoteTakenApart(deposit);
            NoteTakenFromCame(deposit, withCare: true);
            job.CargoType = good;
            job.CargoAmount += extracted;
            NoteGathered(good, extracted);
            NoteTaken(worker.Side, good, extracted);
            if (WantsDeed(worker.Side, DeedKind.GatherOutside) && IsFarFromHome(worker.Side, deposit.Position))
            {
                NoteDeed(worker.Side, DeedKind.GatherOutside, extracted, good: good);
            }
        }

        if (job.CargoAmount > 0)
        {
            NoteLoadTaken(worker);
        }

        if (job.CargoAmount >= capacity)
        {
            StartMovingToStation(worker);
            return;
        }

        if (deposit.IsDepleted && !wasEmpty)
        {
            if (job.CargoAmount <= 0)
            {
                MoveToNextDepositOrIdle(worker);
            }
            else if (!TryFillUpBeside(worker, deposit))
            {
                StartMovingToStation(worker);
            }
        }
    }

    private void TickMovingToStation(UnitState worker)
    {
        GatheringState job = worker.Gathering!;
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
            job.Phase = GatheringPhase.Unloading;
            job.UnloadTimer = 0f;
            return;
        }

        if (!worker.Mover.IsMoving && worker.RepathCooldown <= 0f)
        {
            worker.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
            if (TryFindInteractionPoint(worker, station.Position, station.Footprint, reach, out Vector3 point, out Vector3[]? path))
            {
                worker.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
            }
            else if (job.IsOneTimeDelivery || !job.StationAfterUnload.IsNone || !job.Pile.IsNone)
            {
                HandleStationLost(worker);
            }
            else
            {
                worker.Mover.Stop(this);
                job.Phase = GatheringPhase.Idle;
            }
        }
    }

    private void TickUnloading(UnitState worker, float dt)
    {
        GatheringState job = worker.Gathering!;
        if (!IsStationStanding(job.Station))
        {
            HandleStationLost(worker);
            return;
        }

        BuildingState station = _buildingsById[job.Station];

        // A Station being Deconstructed, made Bigger or broken takes no deliveries: the Worker waits at it with its cargo.
        if (!station.IsOperational || station.Works.IsClosed)
        {
            return;
        }

        float unloadSeconds = SimMath.Max(0.05f, Definitions.GetUnit(worker.Definition).Gathering!.UnloadSeconds);
        job.UnloadTimer += dt;
        if (job.UnloadTimer < unloadSeconds)
        {
            return;
        }

        if (job.HasCargo && job.CargoType is DefinitionId cargo && TakesDeliveryOf(station, cargo))
        {
            HandIn(station, OnceHome(station.Side, cargo), job.CargoAmount);
            job.CargoAmount = 0;
        }

        job.UnloadTimer = 0f;
        GoOnAfterUnloading(worker, job);
    }

    /// <summary>Its cargo is unloaded: back to its Pile, on to the Station it was sent to or to the next Deposit, or done after a one-time delivery.</summary>
    private void GoOnAfterUnloading(UnitState worker, GatheringState job)
    {
        if (IsBringingClearedLoad(worker))
        {
            EndClearedLoadTrip(worker);
            return;
        }

        if (job.IsOneTimeDelivery)
        {
            ClearWork(worker);
            worker.Mover.Stop(this);
            return;
        }

        if (!job.Pile.IsNone)
        {
            ReturnToPile(worker);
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

    private void BeginStationTrip(UnitState worker, EntityId station, bool inReach, Vector3 point, Vector3[]? path)
    {
        GatheringState job = worker.Gathering!;
        job.Station = station;
        job.Phase = inReach ? GatheringPhase.Unloading : GatheringPhase.MovingToStation;
        if (inReach)
        {
            worker.Mover.Stop(this);
        }
        else
        {
            worker.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
        }
    }

    private void StartMovingToStation(UnitState worker)
    {
        GatheringState job = worker.Gathering!;
        if (!IsStationStanding(job.Station))
        {
            HandleStationLost(worker);
            return;
        }

        if (_stores != null)
        {
            // The next tick looks for the nearest place with room.
            job.Phase = GatheringPhase.MovingToStation;
            worker.RepathCooldown = 0f;
            worker.Mover.Stop(this);
            return;
        }

        BuildingState station = _buildingsById[job.Station];
        if (TryFindInteractionPoint(worker, station.Position, station.Footprint, InteractionReachOf(worker), out Vector3 point, out Vector3[]? path))
        {
            job.Phase = GatheringPhase.MovingToStation;
            worker.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
        }
        else
        {
            worker.Mover.Stop(this);
            job.Phase = GatheringPhase.Idle;
        }
    }

    private void RecoverAfterDepositUnavailable(UnitState worker)
    {
        GatheringState job = worker.Gathering!;
        if (_buildingsById.TryGetValue(job.Station, out BuildingState? station)
            && TryGetStationGood(station, out DefinitionId stationGood)
            && job.CargoAmount > 0
            && job.CargoType == stationGood)
        {
            if (!_deposits.TryGet(job.Deposit, out DepositState? lost) || !lost.IsDepleted || !TryFillUpBeside(worker, lost))
            {
                StartMovingToStation(worker);
            }

            return;
        }

        MoveToNextDepositOrIdle(worker);
    }

    private void MoveToNextDepositOrIdle(UnitState worker)
    {
        GatheringState job = worker.Gathering!;
        if (!IsStationStanding(job.Station) || !TryGetStationGood(job.Station, out _))
        {
            HandleStationLost(worker);
            return;
        }

        if (TryFindReachableDeposit(worker, _buildingsById[job.Station], out EntityId deposit, out Vector3 point, out Vector3[]? path))
        {
            GoToDeposit(worker, deposit, point, path);
        }
        else if (!TryWaitForGround(worker, _buildingsById[job.Station]))
        {
            job.Deposit = EntityId.None;
            job.Phase = GatheringPhase.Idle;
            worker.Mover.Stop(this);
        }
    }

    /// <summary>
    /// Construction site <paramref name="site"/> finished: its builders stand the same tick. (A lost
    /// Station or site is noticed on the Worker's own next tick instead.)
    /// </summary>
    private void ReleaseBuildersOf(EntityId site)
    {
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && unit.Builder != null && unit.Builder.ConstructionSite == site)
            {
                HandleConstructionEnded(unit);
            }
        }
    }

    /// <summary>Gives Worker <paramref name="unit"/> <paramref name="amount"/> cargo of <paramref name="good"/> (staging and tests).</summary>
    public void SetWorkerCargo(EntityId unit, DefinitionId good, int amount)
    {
        if (_unitsById.TryGetValue(unit, out UnitState? worker) && worker.Gathering != null)
        {
            _stores?.Note(GoodsFlow.Used, [new GoodAmount(worker.Gathering.CargoType ?? good, worker.Gathering.CargoAmount)]);
            worker.Gathering.CargoType = good;
            worker.Gathering.CargoAmount = SimMath.Max(0, amount);
            NoteGathered(good, worker.Gathering.CargoAmount);
        }
    }

    private void HandleStationLost(UnitState worker)
    {
        if (IsBringingClearedLoad(worker))
        {
            EndClearedLoadTrip(worker);
            return;
        }

        if (worker.Gathering is { Pile.IsNone: false })
        {
            BringPileCargoHome(worker);
            return;
        }

        ClearWork(worker);
        worker.Mover.Stop(this);
    }

    private void TickMovingToConstructionSite(UnitState worker)
    {
        BuilderState job = worker.Builder!;
        if (!_buildingsById.TryGetValue(job.ConstructionSite, out BuildingState? site) || !NeedsBuilder(site, job.RepairHpPerSecond))
        {
            HandleConstructionEnded(worker);
            return;
        }

        if (site.WaitsForGround)
        {
            TickSiteClearing(worker, site);
            return;
        }

        float reach = InteractionReachOf(worker);
        if (IsInBuildReach(worker, site))
        {
            worker.Mover.Stop(this);
            job.Phase = BuilderPhase.Building;
            return;
        }

        if (!worker.Mover.IsMoving && worker.RepathCooldown <= 0f)
        {
            worker.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
            if (TryFindInteractionPoint(worker, site.Position, site.Footprint, reach, out Vector3 point, out Vector3[]? path))
            {
                worker.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
            }
            else
            {
                HandleConstructionEnded(worker);
            }
        }
    }

    private void TickBuildingSite(UnitState worker)
    {
        BuilderState job = worker.Builder!;
        if (!_buildingsById.TryGetValue(job.ConstructionSite, out BuildingState? site) || !NeedsBuilder(site, job.RepairHpPerSecond))
        {
            HandleConstructionEnded(worker);
            return;
        }

        if (site.WaitsForGround)
        {
            TickSiteClearing(worker, site);
            return;
        }

        if (!IsInBuildReach(worker, site))
        {
            job.Phase = BuilderPhase.MovingToConstructionSite;
            worker.RepathCooldown = 0f;
            TickMovingToConstructionSite(worker);
        }
        else if (!site.IsUnderConstruction)
        {
            site.Repair(job.RepairHpPerSecond * TickRate.TickSeconds);
        }
    }

    private void HandleConstructionEnded(UnitState worker)
    {
        ReleaseConstructionSite(worker);
        if (!IsBringingClearedLoad(worker))
        {
            worker.Mover.Stop(this);
            BringLastLoad(worker);
        }
    }
}
