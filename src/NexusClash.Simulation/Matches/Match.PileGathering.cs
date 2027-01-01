using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Gather Pile Order: a Worker fills up at a Pile as it does at a Deposit and brings its cargo to the
/// nearest of its Side's buildings that takes the Good, trip by trip. With its Pile gone it goes on to the
/// next one its Side sees near there, unless it has other Orders waiting; the Order ends when there is none.
/// Who has a building for the Good is asked anew for each trip, so losing one only sends it elsewhere.
/// </summary>
public sealed partial class Match
{
    /// <summary>The Side must see the Pile when it gives the Order; a Pile it doesn't see is refused as one that isn't there.</summary>
    private OrderRejection ValidatePileTarget(SideId issuer, EntityId target) =>
        TryGetPile(target, out GroundPile? pile) && Fog.IsVisible(issuer, pile.Position) ? OrderRejection.None : OrderRejection.TargetNotVisible;

    private WorkerOrderRejection GatherPile(EntityId unit, EntityId target)
    {
        if (_stores != null && _unitsById.TryGetValue(unit, out UnitState? raider) && raider is { IsAlive: true, Stealing: not null })
        {
            return StartRaid(raider, target) == OrderRejection.None ? WorkerOrderRejection.None : WorkerOrderRejection.PileUnreachable;
        }

        if (!_unitsById.TryGetValue(unit, out UnitState? worker) || !worker.IsAlive || worker.Gathering is not GatheringState job)
        {
            return WorkerOrderRejection.CannotGather;
        }

        if (!TryGetPile(target, out GroundPile? pile))
        {
            return WorkerOrderRejection.PileUnreachable;
        }

        GatheringRecord record = Definitions.GetUnit(worker.Definition).Gathering!;
        if (!CanTakePile(record, pile.Good))
        {
            return WorkerOrderRejection.CannotGatherGood;
        }

        if (!_buildings.Any(building => building.Side == worker.Side && building.IsOperational && TakesDeliveryOf(building, pile.Good)))
        {
            return WorkerOrderRejection.NoCargoStation;
        }

        // Cargo it can't add to goes to its own Station first.
        bool unloadsFirst = job.HasCargo && (job.CargoType != pile.Good || job.CargoAmount >= PileLoadOf(record));
        Vector3[]? path;
        if (unloadsFirst)
        {
            if (!TryFindClosestCargoStation(worker, job.CargoType, out EntityId station, out bool inReach, out Vector3 stationPoint, out path))
            {
                return WorkerOrderRejection.NoCargoStation;
            }

            ClearOrders(worker);
            BeginStationTrip(worker, station, inReach, stationPoint, path);
        }
        else
        {
            if (!TryFindInteractionPoint(worker, pile.Position, Vector2.Zero, InteractionReachOf(worker), out Vector3 point, out path))
            {
                return WorkerOrderRejection.PileUnreachable;
            }

            ClearOrders(worker);
            job.Phase = GatheringPhase.MovingToDeposit;
            worker.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
        }

        job.Pile = target;
        job.PileGround = pile.Position;
        return WorkerOrderRejection.None;
    }

    private void TickMovingToPile(UnitState worker)
    {
        GatheringState job = worker.Gathering!;
        if (!TryGetPile(job.Pile, out GroundPile? pile))
        {
            LeaveEmptyPile(worker);
            return;
        }

        if (IsWithinReach(worker, pile.Position, InteractionReachOf(worker)))
        {
            worker.Mover.Stop(this);
            job.Phase = GatheringPhase.Gathering;
            job.GatherUnitTimer = 0f;
            job.UnloadTimer = 0f;
        }
        else if (!worker.Mover.IsMoving && worker.RepathCooldown <= 0f && !TryWalkToPile(worker, pile))
        {
            LeaveEmptyPile(worker);
        }
    }

    private void TickGatheringPile(UnitState worker, float seconds)
    {
        GatheringState job = worker.Gathering!;
        if (!TryGetPile(job.Pile, out GroundPile? pile))
        {
            LeaveEmptyPile(worker);
            return;
        }

        // It may have rolled away.
        if (!IsWithinReach(worker, pile.Position, InteractionReachOf(worker)))
        {
            if (!TryWalkToPile(worker, pile))
            {
                LeaveEmptyPile(worker);
            }

            return;
        }

        GatheringRecord record = Definitions.GetUnit(worker.Definition).Gathering!;
        int capacity = PileLoadOf(record);
        if (_stores != null)
        {
            if (job.CargoAmount >= capacity)
            {
                BringPileCargoHome(worker);
            }
            else if (pile.Amount <= 0)
            {
                LeaveEmptyPile(worker);
            }
            else if (FinishHandling(worker, job))
            {
                _takers.Add(worker);
            }

            return;
        }

        float secondsPerUnit = SimMath.Max(0.1f, record.FillSeconds) / capacity;
        job.GatherUnitTimer += seconds * WorkerSpeedOf(worker);
        while (job.GatherUnitTimer >= secondsPerUnit && job.CargoAmount < capacity && pile.Amount > 0)
        {
            job.GatherUnitTimer -= secondsPerUnit;
            pile.TakeOne();
            job.CargoType = pile.Good;
            job.CargoAmount++;
        }

        if (job.CargoAmount >= capacity)
        {
            BringPileCargoHome(worker);
        }
        else if (pile.Amount <= 0)
        {
            LeaveEmptyPile(worker);
        }
    }

    /// <summary>Its Pile is empty, gone or out of reach: it tops up at another one near, or brings what it has home.</summary>
    private void LeaveEmptyPile(UnitState worker)
    {
        GatheringState job = worker.Gathering!;
        if (worker.Queue.Count > 0 && (!job.HasCargo || worker.Queue.Entries[0].Kind == UnitOrderKind.GatherPile))
        {
            StopGatheringPiles(worker);
        }
        else if (!TryGoToNextPile(worker))
        {
            BringPileCargoHome(worker);
        }
    }

    /// <summary>After a trip home: back to its Pile, else to another near there; the Order ends without one.</summary>
    private void ReturnToPile(UnitState worker)
    {
        if (!(TryGetPile(worker.Gathering!.Pile, out GroundPile? pile) && TryWalkToPile(worker, pile)) && !TryGoToNextPile(worker))
        {
            StopGatheringPiles(worker);
        }
    }

    private void BringPileCargoHome(UnitState worker)
    {
        GatheringState job = worker.Gathering!;
        if (job.HasCargo && TryFindClosestCargoStation(worker, job.CargoType, out EntityId station, out bool inReach, out Vector3 point, out Vector3[]? path))
        {
            job.UnloadTimer = 0f;
            BeginStationTrip(worker, station, inReach, point, path);
        }
        else
        {
            StopGatheringPiles(worker);
        }
    }

    /// <summary>The Order is over; the Worker keeps what it holds.</summary>
    private void StopGatheringPiles(UnitState worker)
    {
        ClearWork(worker);
        worker.Mover.Stop(this);
    }

    private bool TryGoToNextPile(UnitState worker)
    {
        GatheringState job = worker.Gathering!;
        if (worker.Queue.Count > 0)
        {
            return false;
        }

        GatheringRecord record = Definitions.GetUnit(worker.Definition).Gathering!;
        float range = Definitions.Rules.ResourceStationDepositRange;
        IEnumerable<GroundPile> near = _piles
            .Where(pile => !pile.IsGone && CanTakePile(record, pile.Good) && (!job.HasCargo || job.CargoType == pile.Good)
                && FlatDistanceSquared(pile.Position, job.PileGround) <= range * range && Fog.IsVisible(worker.Side, pile.Position))
            .OrderBy(pile => FlatDistanceSquared(pile.Position, worker.Position)).ThenBy(pile => pile.Id);
        foreach (GroundPile pile in near)
        {
            if (TryWalkToPile(worker, pile))
            {
                return true;
            }
        }

        return false;
    }

    private bool TryWalkToPile(UnitState worker, GroundPile pile)
    {
        worker.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
        if (!TryFindInteractionPoint(worker, pile.Position, Vector2.Zero, InteractionReachOf(worker), out Vector3 point, out Vector3[]? path))
        {
            return false;
        }

        GatheringState job = worker.Gathering!;
        job.Station = EntityId.None;
        job.Pile = pile.Id;
        job.PileGround = pile.Position;
        job.Phase = GatheringPhase.MovingToDeposit;
        worker.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
        return true;
    }

    /// <summary>True when Workers unload <paramref name="good"/> at <paramref name="building"/>: a Station for it, or a building that takes it from Piles. Where Goods lie in stores it is any with room for it.</summary>
    internal bool TakesDeliveryOf(BuildingState building, DefinitionId? good)
    {
        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        return good is DefinitionId named && (_stores != null ? _stores.RoomAt(building.Id, named, gathered: true) > 0 : record.StationGood == good || record.DeliveryGood == good || (record.IsHq && ComesHere(named)));
    }

    private bool TakesPiles(EntityId building) =>
        _buildingsById.TryGetValue(building, out BuildingState? state) && Definitions.GetBuilding(state.Definition).DeliveryGood != null;

    private static float FlatDistanceSquared(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X;
        float dz = a.Z - b.Z;
        return (dx * dx) + (dz * dz);
    }
}
