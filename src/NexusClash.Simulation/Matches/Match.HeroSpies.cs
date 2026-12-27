using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A Hero that marks whom it hits (<see cref="ConditionsOnHit"/>), throws blades (<see cref="BladeFan"/>), sends a storm from place to place
/// (<see cref="DamageStorm.MoveSpeed"/>), knows other Sides' Stockpiles (<see cref="KnownStockpiles"/>) and spoils what they make (<see cref="SpoilBatch"/>).
/// </summary>
public sealed partial class Match
{
    /// <summary>True while a Hero of a Side the Seat of <paramref name="seat"/> gives Orders for makes the Stockpile of <paramref name="other"/> known to it, a shop beside the HQ of that Side does, or somebody read its books.</summary>
    internal bool KnowsStockpileOf(SideId seat, SideId other)
    {
        if (SeesThroughShopWindow(seat, other) || HasReadBooksOf(seat, other))
        {
            return true;
        }

        foreach (SideId side in _sides)
        {
            if (Control.MayOrder(seat, side) && HeroInPlay(side) is UnitState hero && HeroRecordOf(hero).EffectOf<KnownStockpiles>() != null
                && HasBuildingInSightOf(other, hero))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasBuildingInSightOf(SideId owner, UnitState hero)
    {
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == owner && building.IsAlive && Fog.IsInSightOf(hero, building))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when someone of <paramref name="viewer"/>'s Team spoiled the batch <paramref name="building"/> finishes next: the only ones who know.</summary>
    internal bool KnowsSpoiled(SideId viewer, BuildingState building)
    {
        if (building.AutomaticFactory is not { IsSpoiled: true } cycle)
        {
            return false;
        }

        foreach (SideId side in _sides)
        {
            if (cycle.IsSpoiledBy(side) && AreAllies(side, viewer))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The storm <paramref name="ability"/> made for <paramref name="side"/> that another cast sends elsewhere; null when a cast makes a new one.</summary>
    internal AbilityArea? AreaToSend(SideId side, AbilityRecord ability) =>
        ability.Effect is DamageStorm { MoveSpeed: > 0f } ? _abilityAreas.Find(area => area.Side == side && area.Ability == ability.Id) : null;

    /// <summary><paramref name="source"/> just hit <paramref name="target"/>: when it is a Hero that does so, puts its conditions on it.</summary>
    private void GiveHitConditions(EntityId source, EntityId target)
    {
        if (_unitsById.TryGetValue(source, out UnitState? unit) && unit.Hero != null && HeroRecordOf(unit).EffectOf<ConditionsOnHit>() is ConditionsOnHit onHit
            && _unitsById.TryGetValue(target, out UnitState? hit) && hit.IsAlive)
        {
            GiveConditions(hit, onHit.Conditions, unit.Side);
        }
    }

    /// <summary>All blades fly at once, so what the hits put on a Unit doesn't count for the others. Returns the end of the fan's middle.</summary>
    private Vector3 ThrowBlades(UnitState hero, BladeFan fan, Vector3 point)
    {
        FaceUnit(hero.Id, point);
        Vector3 from = hero.Position;
        List<EntityId> hits = [];
        for (int i = 0; i < fan.Blades; i++)
        {
            Vector3 to = from + (HeadingOf(hero.Yaw + fan.AngleOf(i)) * fan.Length);
            foreach (EntityId enemy in EnemiesUpToWall(hero.Side, from, ref to, fan.Width))
            {
                int most = TryGetTarget(enemy, out TargetShape shape) && shape.DistanceToEdge(from) <= fan.CloseRange ? fan.MostHitsClose : 1;
                if (hits.FindAll(hit => hit == enemy).Count < most)
                {
                    hits.Add(enemy);
                }
            }
        }

        List<EntityId> landed = [];
        foreach (EntityId enemy in hits)
        {
            if (DealDamage(enemy, fan.Damage, hero.Id))
            {
                landed.Add(enemy);
            }
        }

        foreach (EntityId enemy in landed)
        {
            GiveHitConditions(hero.Id, enemy);
        }

        return from + (HeadingOf(hero.Yaw) * fan.Length);
    }

    private static Vector3 HeadingOf(float yaw) => new((float)SimMath.Sin(yaw), 0f, (float)SimMath.Cos(yaw));

    /// <summary>One tick on the way of <paramref name="area"/> to where it was sent.</summary>
    private void MoveStorm(AbilityArea area, DamageStorm storm)
    {
        float left = UnitMover.FlatDistance(area.Position, area.Exit);
        float step = storm.MoveSpeed * TickRate.TickSeconds;
        if (left > 0f)
        {
            Vector3 to = left <= step ? area.Exit : Vector3.Lerp(area.Position, area.Exit, step / left);
            area.MoveTo(to with { Y = GroundHeightAt(to) });
        }
    }

    private void SlowAttacksIn(AbilityArea area, DamageStorm storm)
    {
        foreach (UnitState unit in _units)
        {
            if (CanHarm(area.Side, unit) && UnitEdgeDistance(unit, area.Position) <= storm.Radius && MayHarm(area.Caster, null, unit))
            {
                unit.Conditions.Give(new UnitCondition(UnitConditionKind.AttackSpeed, OneTickOfCondition, storm.AttackFactor), area.Side);
            }
        }
    }

    /// <summary>How fast enemy storms let <paramref name="turret"/> fire, as a share of its own rate; the slowest counts.</summary>
    private float StormFactorOf(BuildingState turret)
    {
        float factor = 1f;
        foreach (AbilityArea area in _abilityAreas)
        {
            if (Definitions.GetAbility(area.Ability).Effect is DamageStorm { AttackFactor: < 1f } storm && !AreAllies(turret.Side, area.Side)
                && DistanceToEdge(turret, area.Position) <= storm.Radius)
            {
                factor = SimMath.Min(factor, storm.AttackFactor);
            }
        }

        return factor;
    }

    /// <summary>Refused where the Hero's Team did it already: a second time would add nothing.</summary>
    private OrderRejection SpoilNextBatch(UnitState hero, BuildingState building, AutomaticFactoryState cycle)
    {
        if (KnowsSpoiled(hero.Side, building))
        {
            return OrderRejection.NothingToAffect;
        }

        cycle.Spoil(hero.Side);
        return OrderRejection.None;
    }
}
