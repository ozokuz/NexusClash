using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Retrain: a Unit walks to a building that offers its change of job, waits there until a place is
/// free and its Side can pay, trains inside (see Match.UnitsInside.cs) and comes out with the new
/// definition, its entity id and its share of HP kept. The training is paid, and the Unit's cargo and Ammo
/// go to its Side's Goods, when it goes in; a change back refunds a share of the change it undoes
/// when it is done. Waiting Units are served in entity-id order.
/// </summary>
public sealed partial class Match
{
    private OrderOutcome SubmitRetrain(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection == OrderRejection.None)
        {
            rejection = ValidateRetrainTarget(issuer, order);
        }

        if (rejection != OrderRejection.None || order.Definition is not DefinitionId to)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState unit in units)
        {
            AcceptReplacing(tally, unit, StartRetrain(unit, order.Target, to));
        }

        return tally.Outcome();
    }

    /// <summary>Why no Unit at all can take Retrain <paramref name="order"/>: its building isn't the issuer's, isn't finished, or trains nobody for that job.</summary>
    private OrderRejection ValidateRetrainTarget(SideId issuer, MatchOrder order)
    {
        if (order.Definition is not DefinitionId to || !Definitions.HasUnit(to))
        {
            return OrderRejection.InvalidUnitType;
        }

        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection != OrderRejection.None || building == null)
        {
            return rejection;
        }

        if (!Definitions.GetBuilding(building.Definition).TrainsFor(to))
        {
            return OrderRejection.JobNotTrainedHere;
        }

        return building.IsOperational ? OrderRejection.None : OrderRejection.NotOperational;
    }

    /// <summary>Gives <paramref name="unit"/> the Order to become a <paramref name="to"/> at building <paramref name="target"/>, in place of its current one.</summary>
    private OrderRejection StartRetrain(UnitState unit, EntityId target, DefinitionId to)
    {
        if (!_buildingsById.TryGetValue(target, out BuildingState? building) || !building.IsOperational)
        {
            return OrderRejection.NotOperational;
        }

        if (Definitions.GetBuilding(building.Definition).RetrainOf(unit.Definition, to) == null)
        {
            return OrderRejection.CannotRetrain;
        }

        bool inReach = IsInRetrainReach(unit, building);
        Vector3 point = unit.Position;
        Vector3[]? path = null;
        if (!inReach && !TryFindInteractionPoint(unit, building.Position, building.Footprint, InteractionReachOf(unit), out point, out path))
        {
            return OrderRejection.TargetUnreachable;
        }

        ClearOrders(unit);
        unit.Retraining = new RetrainState(target, to);
        if (inReach)
        {
            unit.Mover.Stop(this);
            unit.Retraining.Phase = RetrainPhase.Waiting;
        }
        else
        {
            unit.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
        }

        return OrderRejection.None;
    }

    private bool IsInRetrainReach(UnitState unit, BuildingState building) =>
        IsWithinReach(unit, ClosestEdgePoint(building.Position, building.Footprint, unit.Position), InteractionReachOf(unit));

    /// <summary>One tick of a Retrain Order outside the building: the walk there, the wait, and going in.</summary>
    private void TickRetrainOrder(UnitState unit, RetrainState order)
    {
        if (!_buildingsById.TryGetValue(order.Building, out BuildingState? building) || !building.IsAlive)
        {
            unit.Retraining = null;
            unit.Mover.Stop(this);
            return;
        }

        bool inReach = IsInRetrainReach(unit, building);
        if (order.Phase == RetrainPhase.Moving)
        {
            if (!inReach)
            {
                KeepWalkingToRetrain(unit, building);
                return;
            }

            unit.Mover.Stop(this);
            order.Phase = RetrainPhase.Waiting;
        }

        if (Definitions.GetBuilding(building.Definition).RetrainOf(unit.Definition, order.To) is not RetrainRecord change)
        {
            unit.Retraining = null;
            return;
        }

        GoodsContext at = new(building.Id, building.Position);
        if (!HasFreePlace(building) || !Goods.CanAfford(unit.Side, at, change.Cost))
        {
            return;
        }

        if (!inReach)
        {
            // It made room for a teammate while it waited: its turn has come, so it walks back.
            order.Phase = RetrainPhase.Moving;
            KeepWalkingToRetrain(unit, building);
            return;
        }

        Goods.TryCharge(unit.Side, at, change.Cost);
        HandInGoods(unit, at);
        order.StartTraining(SimMath.Max(Definitions.Rules.MinimumProductionSeconds, change.Seconds));
        EnterBuilding(unit, building);
    }

    private void KeepWalkingToRetrain(UnitState unit, BuildingState building)
    {
        if (unit.Mover.IsMoving || unit.RepathCooldown > 0f)
        {
            return;
        }

        unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
        if (TryFindInteractionPoint(unit, building.Position, building.Footprint, InteractionReachOf(unit), out Vector3 point, out Vector3[]? path))
        {
            unit.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
        }
        else
        {
            unit.Retraining = null;
        }
    }

    /// <summary>Puts the cargo <paramref name="unit"/> carries and the Ammo left in its Magazine into its Side's Goods.</summary>
    private void HandInGoods(UnitState unit, GoodsContext at)
    {
        if (unit.Gathering is { HasCargo: true, CargoType: DefinitionId cargo } job)
        {
            Goods.Deposit(unit.Side, at, cargo, job.CargoAmount);
            job.CargoAmount = 0;
            job.CargoType = null;
        }

        if (unit.Weapon is { HasMagazine: true } weapon && Definitions.GetUnit(unit.Definition).Weapon?.Magazine is MagazineRecord magazine)
        {
            Goods.Deposit(unit.Side, at, magazine.Good, weapon.Ammo);
            weapon.Ammo = 0;
        }
    }

    /// <summary>One tick of the training inside <paramref name="building"/>, in entity-id order; whoever is done comes out.</summary>
    private void TickRetraining(BuildingState building)
    {
        for (int i = 0; i < _unitsInside.Count;)
        {
            UnitState unit = _unitsInside[i];
            if (unit.Inside == building.Id && unit.Retraining is { Phase: RetrainPhase.Training } order && order.Advance(TickRate.TickSeconds))
            {
                // It leaves the list, so the next one takes its place.
                CompleteRetraining(unit, order, building);
            }
            else
            {
                i++;
            }
        }
    }

    private void CompleteRetraining(UnitState unit, RetrainState order, BuildingState building)
    {
        if (Definitions.GetBuilding(building.Definition).RetrainOf(order.To, unit.Definition) is RetrainRecord undone)
        {
            RefundShare(unit.Side, new GoodsContext(building.Id, building.Position), undone.Cost, Definitions.Rules.DeconstructRefundFraction);
        }

        unit.Retraining = null;
        unit.Become(Definitions.GetUnit(order.To));
        LeaveBuilding(unit, building);
    }

    /// <summary>
    /// The definition <paramref name="unit"/> has once its current Order and its Order queue are done:
    /// the job of its last Retrain, so what follows a Retrain is checked against the new job.
    /// </summary>
    private DefinitionId DefinitionAfterQueue(UnitState unit)
    {
        for (int i = unit.Queue.Count - 1; i >= 0; i--)
        {
            if (unit.Queue.Entries[i].Definition is DefinitionId to)
            {
                return to;
            }
        }

        return unit.Retraining?.To ?? unit.Definition;
    }

    /// <summary>The Unit <paramref name="unit"/> will be once its Orders are done; null when none of them is to Retrain.</summary>
    internal DefinitionId? JobAfterOrdersOf(UnitState unit)
    {
        DefinitionId job = DefinitionAfterQueue(unit);
        return job == unit.Definition && unit.Retraining == null ? null : job;
    }

    /// <summary>Whether <paramref name="unit"/> can queue Retrain <paramref name="order"/> after what it already has to do.</summary>
    private bool CanQueueRetrain(UnitState unit, QueuedOrder order) =>
        order.Definition is DefinitionId to
        && _buildingsById.TryGetValue(order.Target, out BuildingState? building)
        && Definitions.GetBuilding(building.Definition).RetrainOf(DefinitionAfterQueue(unit), to) != null;
}
