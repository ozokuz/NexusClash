using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Shots, damage and the tick events views play. A shot is resolved at once: one roll on the match
/// RNG for an uphill shot across a Cliff, one for a target with a shield, damage applied straight away, and a <see cref="ShotFired"/>
/// event. Where a missed shot lands and the tracer it draws are the views' business.
/// </summary>
public sealed partial class Match
{
    private static readonly Vector3 _unitMuzzle = new(0f, 0.67f, 0f);
    private static readonly Vector3 _unitAim = new(0f, 0.5f, 0f);
    private static readonly Vector3 _turretMuzzle = new(0f, 1.6f, 0f);
    private static readonly Vector3 _turretAim = new(0f, 0.5f, 0f);

    private readonly List<TickEvent> _tickEvents = new();

    /// <summary>The events of the tick running so far: what a Bot sees of the tick it gives orders in.</summary>
    internal IReadOnlyList<TickEvent> TickEvents => _tickEvents;

    /// <summary>
    /// True when a shot from <paramref name="shooter"/> at <paramref name="target"/> climbs across a
    /// Cliff onto High ground. Level, downhill and straight-up-Ramp shots are not.
    /// </summary>
    private static bool IsUphillCliffShot(MapTerrain? terrain, Vector3 shooter, Vector3 target)
    {
        return terrain != null && terrain.IsHighGroundOver(target, shooter) && terrain.CrossesCliffUpward(shooter, target);
    }

    private void TickTurret(BuildingState turret, TurretState weapon, bool matchEnded)
    {
        const float seconds = TickRate.TickSeconds;
        if (!turret.IsOperational || matchEnded)
        {
            weapon.Target = EntityId.None;
            return;
        }

        float speed = WorkSpeedOf(turret) * StormFactorOf(turret);
        if (weapon.ShotCooldown > 0f)
        {
            weapon.ShotCooldown = SimMath.Max(0f, weapon.ShotCooldown - (seconds * speed));
        }

        BuildingRecord record = Definitions.GetBuilding(turret.Definition);
        float range = SimMath.Max(0.5f, record.WeaponRange);
        int damage = SimMath.Max(1, record.WeaponDamage);
        float interval = SimMath.Max(0.05f, record.ShotInterval);

        UnitState? target = NearestVisibleEnemyUnit(turret.Side, turret.Position, range, fightersOnly: false);
        weapon.Target = target?.Id ?? EntityId.None;
        GoodsContext at = new(turret.Id, turret.Position) { Reach = GoodsReach.InTray };
        if (record.Magazine > 0)
        {
            if (target != null && weapon.ShotCooldown <= 0f && speed > 0f)
            {
                weapon.ShotsLeft--;
                weapon.ShotCooldown = interval;
                ResolveShot(turret.Id, turret.Side, turret.Position, turret.Position + _turretMuzzle, target.Id, target.Position + _turretAim, damage, record.WeaponBlast);
                if (weapon.ShotsLeft <= 0)
                {
                    Remove(turret);
                }
            }

            return;
        }

        if (record.WeaponGood is not DefinitionId good)
        {
            return;
        }

        bool needsGoods = turret.Side != SideId.Neutral;
        weapon.OutOfAmmo = needsGoods && Goods.Available(turret.Side, at, good) <= 0;
        if (target == null || weapon.OutOfAmmo || weapon.ShotCooldown > 0f || speed <= 0f)
        {
            return;
        }

        if (needsGoods && !Goods.TryCharge(turret.Side, at, good, 1))
        {
            weapon.OutOfAmmo = true;
            return;
        }

        weapon.ShotCooldown = interval;
        weapon.OutOfAmmo = needsGoods && Goods.Available(turret.Side, at, good) <= 0;
        ResolveShot(turret.Id, turret.Side, turret.Position, turret.Position + _turretMuzzle, target.Id, target.Position + _turretAim, damage, record.WeaponBlast);
    }

    /// <summary>The nearest live, visible enemy Unit (only those that fight or help those who do with <paramref name="fightersOnly"/>) whose edge is within <paramref name="range"/>; no other than <paramref name="only"/> when that is given.</summary>
    private UnitState? NearestVisibleEnemyUnit(SideId side, Vector3 from, float range, bool fightersOnly, EntityId only = default)
    {
        UnitState? nearest = null;
        float best = float.MaxValue;
        foreach (UnitState candidate in _units)
        {
            if (!candidate.IsAlive || (!only.IsNone && candidate.Id != only) || (fightersOnly && !candidate.DrawsFire) || !IsHostile(candidate, side))
            {
                continue;
            }

            float distance = UnitEdgeDistance(candidate, from);
            if (distance > range + 0.05f || distance >= best || !IsVisibleTo(side, candidate.Id))
            {
                continue;
            }

            best = distance;
            nearest = candidate;
        }

        return nearest;
    }

    private bool IsVisibleTo(SideId side, EntityId id) => Fog.IsVisibleTo(side, id);

    private static float UnitEdgeDistance(UnitState unit, Vector3 from)
    {
        Vector3 edge = unit.ClosestEdgePoint(from);
        float dx = from.X - edge.X;
        float dz = from.Z - edge.Z;
        return SimMath.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>
    /// Fires one shot at <paramref name="target"/>, or at the enemy Hero standing as a wall in its way, from <paramref name="shooter"/> standing at <paramref name="shooterPosition"/>:
    /// reveals a High-ground shooter to the target's Side, rolls an uphill miss and then the target's
    /// shield, deals the damage on a hit and records a <see cref="ShotFired"/> event.
    /// </summary>
    private void ResolveShot(
        EntityId shooter, SideId side, Vector3 shooterPosition, Vector3 muzzle, EntityId target, Vector3 aim, int damage, BlastRecord? blast)
    {
        if (!TryGetTarget(target, out TargetShape shape))
        {
            return;
        }

        if (WallAcross(side, shooterPosition, shape.Center, target, out Vector3 crossing) is UnitState wall && TryGetTarget(wall.Id, out TargetShape wallShape))
        {
            target = wall.Id;
            shape = wallShape;
            aim = crossing with { Y = aim.Y };
        }

        MapTerrain? terrain = Map?.Terrain;
        MatchRulesRecord rules = Definitions.Rules;
        if (terrain != null && terrain.IsHighGroundOver(shooterPosition, shape.Center) && rules.HighGroundRevealSeconds > 0f)
        {
            Fog.Reveal(shape.Side, shooter, rules.HighGroundRevealSeconds);
        }

        float missChance = IsUphillCliffShot(terrain, shooterPosition, shape.Center) ? SimMath.Clamp(rules.UphillMissChance, 0f, 1f) : 0f;
        ShotResult result = Roll(missChance) ? ShotResult.Missed
            : blast != null && Roll(blast.ScatterChance) ? ShotResult.Scattered
            : Roll(ShieldBlockChanceOf(target)) ? ShotResult.Blocked
            : ShotResult.Hit;
        if (blast != null && result != ShotResult.Missed)
        {
            Burst(shooter, side, shooterPosition, muzzle, target, shape, aim, damage, blast, result);
            return;
        }

        _tickEvents.Add(new ShotFired(_tick, side, muzzle, shooter, target, aim, result));
        if (result == ShotResult.Hit)
        {
            bool landed = DealDamage(target, damage, shooter);
            DrainMagazine(shooter, target);
            if (landed)
            {
                GiveHitConditions(shooter, target);
            }
        }
    }

    /// <summary>True with <paramref name="chance"/>; draws from the match RNG only when the answer is open.</summary>
    private bool Roll(float chance) => chance > 0f && (chance >= 1f || Random.NextDouble() < chance);

    /// <summary>The chance that <paramref name="target"/>'s shield blocks a shot; 0 for one without a shield and for a building.</summary>
    private float ShieldBlockChanceOf(EntityId target) =>
        !_unitsById.TryGetValue(target, out UnitState? unit) ? 0f
            : unit.Conditions.IsBlocking ? 1f
            : Definitions.GetUnit(unit.Definition).ShieldBlockChance;

    /// <summary>
    /// Deals <paramref name="amount"/> damage from <paramref name="source"/> to a Unit or building and records it: with what
    /// Heroes, Hoards and neighbours change and both Units' conditions, then off a Unit's armour before its HP. A braced building takes none. What the
    /// rules themselves deal (from <see cref="EntityId.None"/>) is dealt as it is. With combat off no Side's damage reaches another's, a Cranked building's explosion included.
    /// False when that or a Hero that turned it away (<see cref="Riposte"/>) stopped the hit, so that it does nothing.
    /// </summary>
    /// <param name="by">The Side it comes from, when the source may be gone; the source's own otherwise.</param>
    private bool DealDamage(EntityId target, int amount, EntityId source, SideId? by = null)
    {
        if (Mode.IsCombatOff && !source.IsNone && (by ?? SideOf(source)) is SideId from && SideOf(target) != from)
        {
            return false;
        }

        amount = DamageWithBonuses(amount, source, target, by);
        if (_unitsById.TryGetValue(target, out UnitState? unit) && unit.IsAlive)
        {
            int toHp = amount;
            SideId? attacker = source.IsNone ? null : by ?? SideOf(source);
            if (attacker is SideId enemy && amount > 0)
            {
                NoteHeroHits(source, unit.Side);
                if (TurnsAway(unit, source, enemy))
                {
                    return false;
                }
            }

            if (!source.IsNone)
            {
                amount = AfterIgnoredHit(unit, amount);
                toHp = AfterConditions(unit, ref amount, attacker);
            }

            NoteHurt(attacker, unit.Side, toHp);
            NoteAttacker(unit, source, attacker);
            if (DamageUnit(target, toHp))
            {
                NoteDefeated(attacker, unit);
                RewardDefeat(source, unit);
            }

            _tickEvents.Add(new EntityDamaged(_tick, unit.Side, unit.Position, target, source, amount, unit.Hp));
            StealWithHit(source, target, unit.Side, unit.Position);
            CallGuards(unit, source);
        }
        else if (_buildingsById.TryGetValue(target, out BuildingState? building) && building.IsAlive && (source.IsNone || !building.Conditions.IsBraced))
        {
            SideId? attacker = source.IsNone ? null : by ?? SideOf(source);
            NoteHeroHits(source, building.Side);
            NoteHurt(attacker, building.Side, amount);
            DamageBuilding(target, amount, by: attacker, source: source);
            _tickEvents.Add(new EntityDamaged(_tick, building.Side, building.Position, target, source, amount, building.Hp));
            StealWithHit(source, target, building.Side, building.Position);
            if (IsHq(building) && !building.IsUnderConstruction && amount > 0)
            {
                _tickEvents.Add(new HqDamaged(_tick, building.Side, building.Position, target, amount));
            }
        }

        return true;
    }

    /// <summary>Damage to a Unit inside a building, where only what stuck to it reaches it; one it kills leaves at the tick's removal point.</summary>
    private void DamageUnitInside(UnitState unit, int amount, EntityId source, SideId by)
    {
        amount = DamageWithBonuses(amount, source, unit.Id, by);
        int toHp = AfterConditions(unit, ref amount, by);
        NoteHurt(by, unit.Side, toHp);
        if (unit.TakeDamage(toHp))
        {
            NoteDefeated(by, unit);
            RewardDefeat(source, unit);
        }

        _tickEvents.Add(new EntityDamaged(_tick, unit.Side, unit.Position, unit.Id, source, amount, unit.Hp));
    }

    /// <summary>What of <paramref name="amount"/> damage from <paramref name="by"/> reaches the HP of <paramref name="unit"/>: its conditions change the amount, then its armour takes its part. An undying one keeps its last HP.</summary>
    private static int AfterConditions(UnitState unit, ref int amount, SideId? by)
    {
        amount = Scaled(amount, unit.Conditions.DamageTakenFactor(by));
        int toHp = unit.Conditions.Absorb(amount);
        if (amount > 0)
        {
            unit.NoteHit();
        }

        return unit.Conditions.IsUndying ? SimMath.Min(toHp, unit.Hp - 1) : toHp;
    }

    private SideId? SideOf(EntityId source) =>
        _unitsById.TryGetValue(source, out UnitState? unit) ? unit.Side
            : _buildingsById.TryGetValue(source, out BuildingState? building) ? building.Side : null;
}
