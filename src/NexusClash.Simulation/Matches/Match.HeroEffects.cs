using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What Heroes' Passive abilities do each time they matter: to damage, to how fast buildings work, to
/// shots, to the Hero itself. They work while the Hero stands on the ground, and stop when it is dead
/// or inside a building. Two Heroes of a Team add their damage; of two that speed up one building the stronger counts.
/// </summary>
public sealed partial class Match
{
    /// <summary>
    /// The damage <paramref name="source"/> deals to <paramref name="target"/> once its Team's Heroes added theirs and both
    /// Sides' Hoards, the neighbours of a building hit and Units' home ground did their part, rounded once for all of them; what the rules themselves deal stays as it is.
    /// </summary>
    /// <param name="by">The Side it comes from, when the source may be gone.</param>
    private int DamageWithBonuses(int amount, EntityId source, EntityId target, SideId? by)
    {
        if (source.IsNone)
        {
            return amount;
        }

        float shared = HoardFactorOf(source, target, by) * NeighbourDamageFactorOf(target) * HomeDamageFactorOf(target);
        if (!_unitsById.TryGetValue(source, out UnitState? unit))
        {
            return Scaled(amount, shared);
        }

        float bonus = 0f;
        foreach (SideId side in _sides)
        {
            if (TryGetHeroEffect(side, unit.Side, out UnitState? hero, out WoundedDamageAura? aura) && IsUnitNear(hero, unit, aura.Radius, aura.Units))
            {
                bonus += aura.MaxBonus * (1f - (unit.Hp / (float)unit.MaxHp));
            }

            if (TryGetHeroEffect(side, unit.Side, out UnitState? leader, out FocusDamage? focus) && leader != unit && leader.Hero?.FocusTarget == target)
            {
                bonus += focus.DamageBonus;
            }
        }

        return Scaled(amount, (1f + bonus) * unit.Conditions.DamageDealtFactor * (HomeGroundOf(unit)?.DamageFactor ?? 1f) * shared);
    }

    /// <summary><paramref name="damage"/> times <paramref name="factor"/>, rounded; at least 1 unless the factor is 0.</summary>
    private static int Scaled(int damage, float factor) =>
        factor == 1f || damage <= 0 ? damage : SimMath.Max(factor > 0f ? 1 : 0, (int)SimMath.Floor((damage * factor) + 0.5f));

    /// <summary>How fast Heroes make <paramref name="building"/> work, as a share of its own rate; 0 while it rests or stands braced.</summary>
    private float HeroWorkFactorOf(BuildingState building)
    {
        float factor = building.Conditions.WorkFactor;
        if (factor <= 0f)
        {
            return 0f;
        }

        float aura = 1f;
        foreach (SideId side in _sides)
        {
            if (TryGetHeroEffect(side, building.Side, out UnitState? hero, out WorkSpeedAura? speed)
                && (speed.Buildings.Count == 0 || speed.Buildings.Contains(building.Definition))
                && DistanceToEdge(building, hero.Position) <= speed.Radius)
            {
                aura = SimMath.Max(aura, speed.Factor);
            }
        }

        return factor * aura;
    }

    /// <summary>The <typeparamref name="T"/> that <paramref name="side"/>'s Hero has for the Units and buildings of <paramref name="other"/>; false for an enemy's, or while that Hero is dead or inside.</summary>
    private bool TryGetHeroEffect<T>(SideId side, SideId other, [NotNullWhen(true)] out UnitState? hero, [NotNullWhen(true)] out T? effect)
        where T : AbilityEffect
    {
        hero = AreAllies(side, other) ? HeroInPlay(side) : null;
        effect = hero == null ? null : HeroRecordOf(hero).EffectOf<T>();
        return effect != null && hero != null;
    }

    /// <summary>The Hero of <paramref name="building"/>'s own Side when it has a <typeparamref name="T"/> and stands within <paramref name="radiusOf"/> it of the building's edge.</summary>
    private bool TryGetOwnHeroNear<T>(
        BuildingState building, [NotNullWhen(true)] out UnitState? hero, [NotNullWhen(true)] out T? effect, Func<T, float> radiusOf)
        where T : AbilityEffect
    {
        if (TryGetHeroEffect(building.Side, building.Side, out hero, out effect) && DistanceToEdge(building, hero.Position) <= radiusOf(effect))
        {
            return true;
        }

        hero = null;
        effect = null;
        return false;
    }

    /// <summary>How fast <paramref name="side"/>'s own Hero makes its Retraining; unlike other Passive abilities, this one does nothing for an ally.</summary>
    private float RetrainSpeedOf(SideId side) =>
        HeroInPlay(side) is UnitState hero && HeroRecordOf(hero).EffectOf<RetrainSpeed>() is RetrainSpeed speed ? speed.Factor : 1f;

    /// <summary>True when this shot of <paramref name="unit"/> takes nothing from its Magazine; draws from the match RNG only near a Hero that gives such a chance.</summary>
    private bool RollFreeShot(UnitState unit)
    {
        foreach (SideId side in _sides)
        {
            if (TryGetHeroEffect(side, unit.Side, out UnitState? hero, out FreeShotAura? aura) && IsUnitNear(hero, unit, aura.Radius, aura.Units))
            {
                return Roll(aura.Chance);
            }
        }

        return false;
    }

    /// <summary>A Hero struck <paramref name="target"/>: it stops taking a site apart, and with <see cref="FocusDamage"/> its Team's Units deal more to it for a while.</summary>
    private void NoteStrike(UnitState unit, EntityId target)
    {
        unit.Hero?.StopStripping();
        if (unit.Hero is HeroState hero && HeroRecordOf(unit).EffectOf<FocusDamage>() is FocusDamage focus)
        {
            hero.Focus(target, focus.Seconds);
        }
    }

    /// <summary>At the removal point: Heroes near a fallen Unit of their Team that can use its parts repair themselves with them.</summary>
    private void SalvageFrom(UnitState fallen)
    {
        foreach (SideId side in _sides)
        {
            if (TryGetHeroEffect(side, fallen.Side, out UnitState? hero, out SalvageAura? aura)
                && aura.Units.Contains(fallen.Definition) && UnitEdgeDistance(fallen, hero.Position) <= aura.Radius)
            {
                hero.Heal(aura.Hp);
            }
        }
    }

    /// <summary>One tick of the Hero part of <paramref name="unit"/>: its cooldowns, taking a site apart, hauling Raw resources, smelling deliveries and taking Piles.</summary>
    private void TickHero(UnitState unit, HeroState hero)
    {
        hero.Tick(TickRate.TickSeconds);
        TickStripping(unit, hero);
        TickFlight(unit, hero);
        if (HeroRecordOf(unit).EffectOf<PassiveHauling>() is PassiveHauling hauling)
        {
            DropHaul(unit, hero, hauling);
            PickUpHaul(unit, hero, hauling);
        }

        if (HeroRecordOf(unit).EffectOf<DeliveryScent>() is DeliveryScent nose && hero.AdvanceNose(TickRate.TickSeconds, nose.EverySeconds))
        {
            hero.Smell(StrongestScents(unit.Side, nose));
        }

        if (HeroRecordOf(unit).EffectOf<PileArmour>() is PileArmour armour && !unit.Forced.IsLeap)
        {
            TakePiles(unit, hero, armour);
        }
    }

    /// <summary>Puts what the Hero hauls into its Side's Goods when it is near its HQ or a Station for that Good.</summary>
    private void DropHaul(UnitState unit, HeroState hero, PassiveHauling hauling)
    {
        if (hero.CargoType is not DefinitionId cargo)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.Side == unit.Side && building.IsOperational
                && (IsHq(building) || (TryGetStationGood(building, out DefinitionId good) && good == cargo))
                && DistanceToEdge(building, unit.Position) <= hauling.DropRange)
            {
                HandIn(building, cargo, hero.CargoAmount);
                hero.Unload();
                return;
            }
        }
    }

    private void PickUpHaul(UnitState unit, HeroState hero, PassiveHauling hauling)
    {
        if (hero.CargoAmount >= hauling.Capacity || !unit.CanWork || !IsStandingIdle(unit) || NearestDepositFor(unit, hero, hauling) is not DepositState deposit)
        {
            hero.StopHauling();
            return;
        }

        if (hero.AdvanceHauling(TickRate.TickSeconds * Environment.GatherSpeedOf(deposit.Good), hauling.SecondsPerGood) && Extract(deposit, 1) is > 0 and int extracted)
        {
            hero.Load(deposit.Good, extracted);
        }
    }

    /// <summary>The nearest Deposit with Yield left that the Hero may haul from where it stands, of the Good it already hauls if any. Like a Worker it leaves young and planted ones alone.</summary>
    private DepositState? NearestDepositFor(UnitState unit, HeroState hero, PassiveHauling hauling)
    {
        DepositState? nearest = null;
        float best = hauling.PickupRange;
        foreach (DepositState deposit in _deposits.Near(unit.Position, best + (Settings.DepositFootprint.X * 0.5f), best + (Settings.DepositFootprint.Y * 0.5f)))
        {
            if (deposit.IsLeftAlone || !IsGatherable(deposit) || (hero.CargoType is DefinitionId cargo && cargo != deposit.Good))
            {
                continue;
            }

            Vector3 edge = ClosestEdgePoint(deposit.Position, Settings.DepositFootprint, unit.Position);
            float distance = Movement.UnitMover.FlatDistance(edge, unit.Position);
            if (distance <= best && (nearest == null || distance < best) && (!hauling.IsFair || MayFetchFairly(unit.Side, deposit)))
            {
                best = distance;
                nearest = deposit;
            }
        }

        return nearest;
    }

    /// <summary>Sends every Unit of the Side near <paramref name="hero"/> that can build to <paramref name="building"/> of its Team, in place of its Orders: to build it, or to repair it when it is finished.</summary>
    private Orders.OrderRejection SendBuilders(UnitState hero, CallBuilders call, BuildingState building)
    {
        if (!AreAllies(building.Side, hero.Side))
        {
            return Orders.OrderRejection.NotOwned;
        }

        if (building.IsDeconstructing || (!building.IsUnderConstruction && !building.IsDamaged))
        {
            return Orders.OrderRejection.NothingToAffect;
        }

        List<UnitState> near = [];
        foreach (UnitState unit in _units)
        {
            if (unit.Side == hero.Side && unit.IsAlive && unit.Builder != null && UnitEdgeDistance(unit, hero.Position) <= call.Radius)
            {
                near.Add(unit);
            }
        }

        bool any = false;
        foreach (UnitState unit in near)
        {
            if (Build(unit.Id, building.Id, call.RepairHpPerSecond) == WorkerOrderRejection.None)
            {
                unit.Queue.Clear();
                any = true;
            }
        }

        return any ? Orders.OrderRejection.None : Orders.OrderRejection.NothingToAffect;
    }

    private HeroRecord HeroRecordOf(UnitState hero) => Definitions.GetUnit(hero.HeroDefinition).Hero
        ?? throw new InvalidOperationException($"\"{hero.Definition}\" is no Hero.");
}
