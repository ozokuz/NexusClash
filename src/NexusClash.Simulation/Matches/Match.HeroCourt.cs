using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A Hero that rules from the front: Units near it guard it (<see cref="GuardedByUnits"/>), a cloud follows an enemy (<see cref="SwarmUnit"/>), new
/// Units arrive beside it (<see cref="ArrivalsAtHero"/>), and it has a building count more neighbours (<see cref="ExtraNeighbours"/>).
/// </summary>
public sealed partial class Match
{
    /// <summary>What the guards near each Side's Hero get for this tick, Side by Side in Seat order.</summary>
    private void TickGuards()
    {
        foreach (SideId side in _sides)
        {
            if (HeroInPlay(side) is not UnitState hero || HeroRecordOf(hero).EffectOf<GuardedByUnits>() is not GuardedByUnits guard)
            {
                continue;
            }

            foreach (UnitState unit in _units)
            {
                if (unit.Side == side && IsUnitNear(hero, unit, guard.Radius, guard.Units))
                {
                    unit.Conditions.Give(new UnitCondition(UnitConditionKind.DamageDealt, OneTickOfCondition, guard.DamageFactor), side);
                }
            }
        }
    }

    /// <summary><paramref name="attacker"/> hit <paramref name="hero"/>: the Idle guards near it that can get there within their leash charge it, when their Side sees it.</summary>
    private void CallGuards(UnitState hero, EntityId attacker)
    {
        if (hero.Hero == null || !hero.IsAlive || HeroRecordOf(hero).EffectOf<GuardedByUnits>() is not GuardedByUnits guard)
        {
            return;
        }

        foreach (UnitState unit in _units)
        {
            if (unit.Side != hero.Side || !IsUnitNear(hero, unit, guard.Radius, guard.Units) || !unit.CanAct
                || unit.Weapon is not { PicksTargets: true, CanStrike: true, Charge: ChargeState charge } weapon
                || !IsStandingIdle(unit) || !TryGetVisibleTarget(unit, attacker, out TargetShape shape))
            {
                continue;
            }

            charge.StandAt(unit.Position, Definitions.Rules.CombatStoppingDistance + Movement.UnitMover.ArrivalTolerance);
            if (IsInWeaponRange(unit, weapon, shape)
                || (TryFindChargePath(unit, weapon, shape, out Vector3 point, out Vector3[]? path) && StaysNear(path, charge, around: null)
                    && unit.Mover.TryMoveToValidated(this, point, path, AttackStoppingDistanceOf(weapon))))
            {
                charge.Call(attacker);
                weapon.Order = CombatOrder.Charging;
            }
        }
    }

    /// <summary>The cloud goes where its Unit goes, inside a building too, and ends with it.</summary>
    private void TickSwarm(AbilityArea area, SwarmUnit swarm, bool stings)
    {
        if (CarrierOf(area) is not UnitState unit)
        {
            area.End();
            return;
        }

        area.MoveTo(unit.Position);
        if (IsOver(area) || !unit.CanBeHit)
        {
            return;
        }

        unit.Conditions.Give(new UnitCondition(UnitConditionKind.SightLimit, OneTickOfCondition, swarm.SightRange), area.Side);
        if (!stings)
        {
            return;
        }

        if (unit.Inside.IsNone)
        {
            DealDamage(unit.Id, swarm.DamagePerSecond, area.Caster, area.Side);
        }
        else
        {
            DamageUnitInside(unit, swarm.DamagePerSecond, area.Caster, area.Side);
        }

        if (!unit.IsAlive)
        {
            area.End();
        }
    }

    /// <summary>Puts a new <paramref name="unit"/> that <paramref name="building"/> brings beside its Side's Hero; false when that takes none in now, or has no room round it.</summary>
    private bool TryArriveAtHero(BuildingState building, DefinitionId unit)
    {
        if (HeroInPlay(building.Side) is not UnitState hero || HeroRecordOf(hero).EffectOf<ArrivalsAtHero>() is not ArrivalsAtHero arrivals
            || !arrivals.Units.Contains(unit) || !IsStandingIdle(hero) || !TryFindPlaceBeside(hero, Definitions.GetUnit(unit).Radius, out Vector3 place))
        {
            return false;
        }

        Vector3 away = place - hero.Position;
        EntityId arrived = SpawnUnit(building.Side, unit, place, (float)SimMath.Atan2(away.X, away.Z));
        _tickEvents.Add(new UnitProduced(_tick, building.Side, place, building.Id, arrived));
        return true;
    }

    /// <summary>The nearest free place round <paramref name="unit"/> for another of <paramref name="radius"/>, with open ground between them.</summary>
    private bool TryFindPlaceBeside(UnitState unit, float radius, out Vector3 place)
    {
        int steps = Definitions.Rules.StepAsideAngleSteps;
        foreach (float ring in Definitions.Rules.StepAsideRings)
        {
            for (int i = 0; i < steps; i++)
            {
                if (TrySampleNavMesh(unit.Position + (Heading(i, steps) * ring), StepAsideOnNavMesh, out place)
                    && Pathfinder.IsStraightWalkable(unit.Position, place, ClosedTo(unit.Side)) && IsBodyClear(place, radius) && !IsCrowdedByUnits(place, 2f * radius))
                {
                    place.Y = GroundHeightAt(place);
                    return true;
                }
            }
        }

        place = default;
        return false;
    }

    private OrderRejection AddNeighbours(BuildingState building, ExtraNeighbours extra)
    {
        if (!building.IsOperational || FactionOf(building.Side).Neighbours == null)
        {
            return OrderRejection.NothingToAffect;
        }

        building.Conditions.AddNeighbours(extra);
        return OrderRejection.None;
    }
}
