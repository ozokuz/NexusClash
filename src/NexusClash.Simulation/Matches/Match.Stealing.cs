using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Stealing (<see cref="StealingRecord"/>): a Unit walks to an enemy Resource Station, factory or HQ, takes Goods from its owner's
/// Stockpile, carries them to an HQ or another building of its own Side that takes them, and goes back for more until it gets another
/// Order. The Goods exist once: in a Stockpile or on the Unit, and back with their owner when the Unit dies.
/// Where Goods lie in stores it goes by other rules, in Match.Raids.cs.
/// </summary>
public sealed partial class Match
{
    private OrderOutcome SubmitSteal(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection == OrderRejection.None)
        {
            rejection = ValidateStealTarget(issuer, order.Target);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState unit in units)
        {
            AcceptReplacing(tally, unit, StartStealing(unit, order.Target));
        }

        return tally.Outcome();
    }

    /// <summary>Why nobody can steal from <paramref name="target"/>. One <paramref name="issuer"/> can't see is refused as an id nothing has.</summary>
    private OrderRejection ValidateStealTarget(SideId issuer, EntityId target)
    {
        if (_stores != null)
        {
            return ValidateRaidTarget(issuer, target);
        }

        OrderRejection rejection = ValidateAttackTarget(issuer, target);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (!Fog.IsVisibleTo(issuer, target))
        {
            return OrderRejection.TargetNotVisible;
        }

        if (!_buildingsById.TryGetValue(target, out BuildingState? building) || !Definitions.CanBeRobbed(building.Definition))
        {
            return OrderRejection.NothingToSteal;
        }

        return building.IsUnderConstruction ? OrderRejection.NotOperational : OrderRejection.None;
    }

    private OrderRejection StartStealing(UnitState unit, EntityId target)
    {
        if (_stores != null)
        {
            return StartRaid(unit, target);
        }

        if (unit.Stealing is not StealingState theft)
        {
            return OrderRejection.CannotSteal;
        }

        if (!TryGetRobbed(unit, target, out BuildingState? building))
        {
            return OrderRejection.InvalidTarget;
        }

        if (!TryPlanWalkTo(unit, building, out Vector3 point, out Vector3[]? path))
        {
            return OrderRejection.TargetUnreachable;
        }

        ClearOrders(unit);
        theft.Building = target;
        if (unit.Stolen != null)
        {
            CarryHome(unit, theft);
            return OrderRejection.None;
        }

        theft.Phase = StealingPhase.MovingToBuilding;
        WalkPlanned(unit, point, path);
        return OrderRejection.None;
    }

    /// <summary>Sends <paramref name="unit"/> to bring what it stole to <paramref name="home"/> once, then stand.</summary>
    private WorkerOrderRejection DeliverStolen(UnitState unit, StealingState theft, EntityId home)
    {
        if (unit.Stolen == null)
        {
            return WorkerOrderRejection.NoCargo;
        }

        if (!_buildingsById.TryGetValue(home, out BuildingState? building) || !building.IsAlive || !(_stores == null ? TakesStolenGoods(home) : _stores.At(home) != null))
        {
            return WorkerOrderRejection.NotAStation;
        }

        if (building.Side != unit.Side)
        {
            return WorkerOrderRejection.EnemyStation;
        }

        if (!(_stores == null ? building.IsOperational : IsOpenForGoods(home)))
        {
            return WorkerOrderRejection.StationUnderConstruction;
        }

        if (_stores?.RoomAt(home, unit.Stolen.Value.Good) <= 0)
        {
            return WorkerOrderRejection.NoRoomForCargo;
        }

        if (!TryPlanWalkTo(unit, building, out Vector3 point, out Vector3[]? path))
        {
            return WorkerOrderRejection.StationUnreachable;
        }

        ClearOrders(unit);
        theft.Phase = StealingPhase.CarryingHome;
        theft.Home = home;
        WalkPlanned(unit, point, path);
        return WorkerOrderRejection.None;
    }

    private void TickStealing(UnitState unit, StealingState theft)
    {
        if (theft.Phase == StealingPhase.CarryingHome)
        {
            if (_stores == null)
            {
                TickCarryingHome(unit, theft);
            }
            else
            {
                TickBringingStolen(unit, theft);
            }

            return;
        }

        if (_stores != null)
        {
            TickRaid(unit, theft);
            return;
        }

        if (!TryGetRobbed(unit, theft.Building, out BuildingState? building))
        {
            EndStealing(unit, theft);
            return;
        }

        if (!IsAtBuilding(unit, building))
        {
            // One that waits walks back when its turn comes: it may have made room for a teammate.
            if (theft.Phase == StealingPhase.WaitingForTurn && !HasRoomForThief(unit, building.Id))
            {
                return;
            }

            theft.Phase = StealingPhase.MovingToBuilding;
            if (!TryKeepWalkingTo(unit, building))
            {
                EndStealing(unit, theft);
            }

            return;
        }

        if (theft.Phase != StealingPhase.Robbing)
        {
            if (!HasRoomForThief(unit, building.Id))
            {
                if (theft.Phase == StealingPhase.MovingToBuilding)
                {
                    unit.Mover.Stop(this);
                    theft.Phase = StealingPhase.WaitingForTurn;
                }

                return;
            }

            unit.Mover.Stop(this);
            theft.Phase = StealingPhase.Robbing;
            theft.Seconds = 0f;
        }

        Rob(unit, theft, building);
    }

    /// <summary>One tick beside <paramref name="building"/>: a hit since the last one starts the time over.</summary>
    private void Rob(UnitState unit, StealingState theft, BuildingState building)
    {
        StealingRecord record = Definitions.GetUnit(unit.Definition).Stealing!;
        theft.Seconds = SimMath.Min(record.Seconds, SimMath.Min(theft.Seconds + TickRate.TickSeconds, unit.SecondsSinceLastDamage));
        if (theft.Seconds < record.Seconds || !building.IsOperational || GoodToStealAt(building) is not DefinitionId good)
        {
            return;
        }

        GoodsContext at = new(building.Id, building.Position) { Reach = GoodsReach.Building };
        int amount = SimMath.Min(record.Amount, Goods.Available(building.Side, at, good));
        if (amount <= 0 || !Goods.TryCharge(building.Side, at, good, amount))
        {
            return;
        }

        unit.Stolen = new StolenGoods(good, amount, building.Side);
        _tickEvents.Add(new GoodsStolen(_tick, building.Side, building.Position, building.Id, good, amount));
        CarryHome(unit, theft);
    }

    private void CarryHome(UnitState unit, StealingState theft)
    {
        theft.Phase = StealingPhase.CarryingHome;
        theft.Home = EntityId.None;
        theft.Seconds = 0f;
        unit.RepathCooldown = 0f;
        unit.Mover.Stop(this);
    }

    private void TickCarryingHome(UnitState unit, StealingState theft)
    {
        if (unit.Stolen == null)
        {
            EndStealing(unit, theft);
            return;
        }

        if (!_buildingsById.TryGetValue(theft.Home, out BuildingState? home) || !home.IsOperational)
        {
            // Without a building that takes the Goods it waits where it is until there is one.
            home = FindHomeForStolen(unit, out Vector3 point, out Vector3[]? path);
            if (home == null)
            {
                return;
            }

            theft.Home = home.Id;
            WalkPlanned(unit, point, path);
        }

        if (!IsAtBuilding(unit, home))
        {
            if (!TryKeepWalkingTo(unit, home))
            {
                theft.Home = EntityId.None;
            }

            return;
        }

        unit.Mover.Stop(this);
        HandInStolen(unit, new GoodsContext(home.Id, home.Position));
        theft.Home = EntityId.None;
        if (!TryGetRobbed(unit, theft.Building, out _))
        {
            EndStealing(unit, theft);
            return;
        }

        theft.Phase = StealingPhase.MovingToBuilding;
        unit.RepathCooldown = 0f;
    }

    private void EndStealing(UnitState unit, StealingState theft)
    {
        theft.End();
        unit.Mover.Stop(this);
    }

    /// <summary>The nearest building <paramref name="unit"/> can reach that takes stolen Goods; looks once per repath time.</summary>
    private BuildingState? FindHomeForStolen(UnitState unit, out Vector3 point, out Vector3[]? path)
    {
        point = unit.Position;
        path = null;
        if (unit.RepathCooldown > 0f)
        {
            return null;
        }

        unit.Mover.Stop(this);
        unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
        BuildingState? nearest = null;
        float closest = float.PositiveInfinity;
        foreach (BuildingState candidate in _buildings)
        {
            if (candidate.Side != unit.Side || !candidate.IsOperational || !TakesStolenGoods(candidate.Id))
            {
                continue;
            }

            float distance = DistanceToEdge(candidate, unit.Position);
            if (distance < closest && TryPlanWalkTo(unit, candidate, out Vector3 there, out Vector3[]? way))
            {
                (closest, nearest, point, path) = (distance, candidate, there, way);
            }
        }

        return nearest;
    }

    /// <summary>Puts what <paramref name="unit"/> stole into its Side's Goods, as the Faction's own Good when it has no use for it.</summary>
    private void HandInStolen(UnitState unit, GoodsContext at)
    {
        if (unit.Stolen is not StolenGoods stolen)
        {
            return;
        }

        if (_stores != null)
        {
            // It was in the match all the time. Everybody has a use for every Good here, so it stays what it is.
            _stores.PutAway(unit.Side, at, stolen.Good, stolen.Amount);
            unit.Stolen = null;
            return;
        }

        DefinitionId good = GoodOnceStolen(unit.Side, stolen.Good);
        Goods.Deposit(unit.Side, at, good, stolen.Amount);
        LeaveScent(at.Building, good, stolen.Amount);
        unit.Stolen = null;
    }

    /// <summary>What stolen <paramref name="good"/> becomes for <paramref name="thief"/>: the Faction's own Good when it has no use for it.</summary>
    private DefinitionId GoodOnceStolen(SideId thief, DefinitionId good)
    {
        FactionRecord faction = FactionOf(thief);
        return faction.UnusedGoodsBecome is DefinitionId instead && !Definitions.GoodsUsedBy(faction).Contains(good) ? instead : good;
    }

    /// <summary>What dead <paramref name="unit"/> stole goes back to the Side it stole it from, whoever killed it. Where Goods lie in stores it dropped it already (<see cref="DropCargoOf"/>).</summary>
    private void ReturnStolen(UnitState unit)
    {
        if (unit.Stolen is StolenGoods stolen)
        {
            Goods.Deposit(stolen.Victim, GoodsContext.SideWide, stolen.Good, stolen.Amount);
            unit.Stolen = null;
        }
    }

    private bool TryGetRobbed(UnitState unit, EntityId id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out BuildingState? building) =>
        _buildingsById.TryGetValue(id, out building) && building.IsAlive && !building.IsUnderConstruction
        && building.Side != SideId.Neutral && Definitions.CanBeRobbed(building.Definition) && !AreAllies(building.Side, unit.Side);

    /// <summary>What a thief takes at <paramref name="building"/>: at a Resource Station its Raw resource, at a factory what its active recipe is for, and at an HQ whatever its owner has most of, the first of those in Good order; null when that is nothing.</summary>
    private DefinitionId? GoodToStealAt(BuildingState building)
    {
        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        if (!record.IsHq)
        {
            return record.StationGood ?? ActiveRecipeOf(building)?.MainGood;
        }

        return MostStoredGood(building.Side, new GoodsContext(building.Id, building.Position) { Reach = GoodsReach.Building });
    }

    /// <summary>What <paramref name="side"/> has most of, the first of those in Good order; null when it has nothing.</summary>
    private DefinitionId? MostStoredGood(SideId side, GoodsContext at)
    {
        GoodAmount most = default;
        foreach (GoodAmount amount in Goods.Available(side, at))
        {
            if (amount.Amount > most.Amount)
            {
                most = amount;
            }
        }

        return most.Amount > 0 ? most.Good : null;
    }

    /// <summary>True while fewer Units than allowed rob <paramref name="target"/>, whichever Sides they are of.</summary>
    private bool HasRoomForThief(UnitState unit, EntityId target) =>
        CountThievesAt(target) < Definitions.GetUnit(unit.Definition).Stealing!.ThievesPerBuilding;

    private int CountThievesAt(EntityId target)
    {
        int robbing = 0;
        foreach (UnitState other in _units)
        {
            if (other.IsAlive && other.Stealing is { Phase: StealingPhase.Robbing } theft && theft.Building == target)
            {
                robbing++;
            }
        }

        return robbing;
    }

    private bool TakesStolenGoods(EntityId building) =>
        _buildingsById.TryGetValue(building, out BuildingState? state)
        && Definitions.GetBuilding(state.Definition) is { IsHq: true } or { TakesStolenGoods: true };

    /// <summary>A hit by <paramref name="source"/>'s weapon on <paramref name="target"/>: takes from its Magazine what the weapon takes.</summary>
    private void DrainMagazine(EntityId source, EntityId target)
    {
        if (_unitsById.TryGetValue(source, out UnitState? attacker)
            && Definitions.GetUnit(attacker.Definition).Weapon is { MagazineDrain: > 0 } weapon
            && _unitsById.TryGetValue(target, out UnitState? hit) && hit.Neutral == null && hit.Weapon is { HasMagazine: true } drained)
        {
            drained.Ammo -= weapon.MagazineDrain;
        }
    }
}
