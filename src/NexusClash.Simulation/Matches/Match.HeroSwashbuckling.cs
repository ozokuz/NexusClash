using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>A Hero that fights by turning hits away (<see cref="Riposte"/>), swings to edges (<see cref="SwingToEdge"/>), cuts everyone near it (<see cref="BladeFlurry"/>) and steals with each hit (<see cref="StealOnHit"/>).</summary>
public sealed partial class Match
{
    /// <summary>
    /// A hit of <paramref name="source"/> comes in on <paramref name="target"/>: true when that is a Hero that turns it away (<see cref="Riposte"/>). It
    /// strikes back when it can and the attacker is near. Either way it is in a fight now.
    /// </summary>
    private bool TurnsAway(UnitState target, EntityId source, SideId attacker)
    {
        if (target.Hero is not HeroState hero || HeroRecordOf(target) is not HeroRecord record || record.EffectOf<Riposte>() is not Riposte riposte
            || AreAllies(attacker, target.Side))
        {
            return false;
        }

        bool ready = !hero.IsFighting;
        hero.NoteFight(riposte.QuietSeconds);
        if (!ready)
        {
            return false;
        }

        bool strikesBack = target.CanAct && target.Weapon != null && TryGetTarget(source, out TargetShape shape)
            && shape.DistanceToEdge(target.Position) <= riposte.Reach && MayAttack(target, source);
        DefinitionId ability = record.AbilityIn(record.SlotOf<Riposte>()!.Value)!.Id;
        _tickEvents.Add(new AbilityCast(_tick, target.Side, target.Position, target.Id, ability, target.Position, strikesBack ? source : EntityId.None));
        if (strikesBack)
        {
            DealDamage(source, Scaled(target.Weapon!.DamagePerShot, riposte.DamageFactor), target.Id);
        }

        return true;
    }

    /// <summary>A Hero that hits an enemy is in a fight, whether or not the hit is turned away.</summary>
    private void NoteHeroHits(EntityId source, SideId target)
    {
        if (_unitsById.TryGetValue(source, out UnitState? unit) && unit.Hero is HeroState hero && HeroRecordOf(unit).EffectOf<Riposte>() is Riposte riposte
            && !AreAllies(unit.Side, target))
        {
            hero.NoteFight(riposte.QuietSeconds);
        }
    }

    /// <summary>A hit of <paramref name="source"/> landed on <paramref name="target"/> of <paramref name="victim"/>: a Hero that steals takes its Goods. What is neutral has none. Where Goods lie in stores he gets only what lies at the building he hits, or in the Depot that serves the place where a Unit stands.</summary>
    private void StealWithHit(EntityId source, EntityId target, SideId victim, Vector3 at)
    {
        if (victim == SideId.Neutral || !_unitsById.TryGetValue(source, out UnitState? thief) || thief.Hero == null
            || HeroRecordOf(thief).EffectOf<StealOnHit>() is not StealOnHit steal
            || AreAllies(thief.Side, victim))
        {
            return;
        }

        GoodsContext from = new(target, at) { Reach = _buildingsById.ContainsKey(target) ? GoodsReach.Building : GoodsReach.WithDepot };
        if (MostStoredGood(victim, from) is not DefinitionId good)
        {
            return;
        }

        int amount = SimMath.Min(steal.Amount, Goods.Available(victim, from, good));
        if (amount > 0 && Goods.TryCharge(victim, from, good, amount))
        {
            // Everybody has a use for every Good where they lie in stores.
            LeaveAt(thief.Side, GoodsContext.At(thief.Position), _stores == null ? GoodOnceStolen(thief.Side, good) : good, amount);
            _tickEvents.Add(new GoodsStolen(_tick, victim, at, target, good, amount));
            NoteHarm(thief.Side, victim, good, amount);
        }
    }

    private OrderRejection SwingTo(UnitState unit, SwingToEdge swing, Vector3 point)
    {
        // A building the fog hides gets the same answer as bare ground.
        if (!IsExplored(unit.Side, point))
        {
            return OrderRejection.TargetNotVisible;
        }

        if (EdgeToSwingTo(unit, swing, point) is not Vector3 edge)
        {
            return OrderRejection.NothingToSwingTo;
        }

        OrderRejection rejection = Leap(unit, new LeapToPoint(swing.Speed, OverCliffs: true, OverBuildings: true), edge);
        if (rejection == OrderRejection.None)
        {
            unit.Hero!.StartSwing();
        }

        return rejection;
    }

    /// <summary>True when <paramref name="unit"/> could swing to <paramref name="point"/> if that was in range: its Side knows the ground and sees what holds the rope.</summary>
    internal bool HoldsRope(UnitState unit, SwingToEdge swing, Vector3 point)
    {
        point.Y = GroundHeightAt(point);
        return IsExplored(unit.Side, point) && EdgeToSwingTo(unit, swing, point) != null;
    }

    /// <summary>Where a rope thrown at <paramref name="point"/> holds: there, or on the near edge of the building it is thrown onto; null when nothing there holds it.</summary>
    private Vector3? EdgeToSwingTo(UnitState unit, SwingToEdge swing, Vector3 point)
    {
        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive && DistanceToEdge(building, point) <= swing.EdgeReach && IsVisibleTo(unit.Side, building.Id))
            {
                return DistanceToEdge(building, point) > 0f ? point : ClosestEdgePoint(building.Position, building.Footprint, unit.Position);
            }
        }

        return IsAtCliffEdge(point, swing.EdgeReach) ? point : null;
    }

    /// <summary>True when the ground within <paramref name="reach"/> of <paramref name="point"/> jumps by more than a Unit can step.</summary>
    internal bool IsAtCliffEdge(Vector3 point, float reach) => Map?.Terrain.IsAtCliffEdge(point, reach) ?? false;

    /// <summary>One tick of a leap took <paramref name="unit"/> on from <paramref name="from"/>: one that swings kicks whoever it passes, each once.</summary>
    internal void KickInPassing(UnitState unit, Vector3 from)
    {
        if (unit.Hero is not { IsSwinging: true } hero || HeroRecordOf(unit).EffectOf<SwingToEdge>() is not SwingToEdge swing)
        {
            return;
        }

        foreach (UnitState other in _units)
        {
            if (!other.CanBeHit || AreAllies(other.Side, unit.Side)
                || UnitMover.FlatDistanceToSegment(other.Position, from, unit.Position) > swing.PathRadius + other.CollisionRadius
                || !hero.KicksFirstTime(other.Id))
            {
                continue;
            }

            if (DealDamage(other.Id, swing.Damage, unit.Id))
            {
                PushAway(other, from, swing.PushMetres, swing.PushSpeed);
            }
        }
    }

    private OrderRejection Flurry(UnitState hero, BladeFlurry flurry)
    {
        List<UnitState> near = [];
        foreach (UnitState other in _units)
        {
            if (other.CanBeHit && !AreAllies(other.Side, hero.Side)
                && UnitEdgeDistance(other, hero.Position) <= flurry.Radius && IsVisibleTo(hero.Side, other.Id))
            {
                near.Add(other);
            }
        }

        if (near.Count == 0)
        {
            return OrderRejection.NothingToAffect;
        }

        UnitState? weakest = null;
        foreach (UnitState other in near)
        {
            DealDamage(other.Id, flurry.Damage, hero.Id);
        }

        foreach (UnitState other in near)
        {
            if (other.IsAlive && (weakest == null || other.Hp < weakest.Hp))
            {
                weakest = other;
            }
        }

        if (weakest != null)
        {
            DealDamage(weakest.Id, flurry.WeakestDamage, hero.Id);
        }

        return OrderRejection.None;
    }
}
