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
        if (IsTruce)
        {
            weapon.ShotCooldown = SimMath.Max(weapon.ShotCooldown, seconds);
        }
        else if (weapon.ShotCooldown > 0f)
        {
            weapon.ShotCooldown = SimMath.Max(0f, weapon.ShotCooldown - (seconds * speed));
        }

        BuildingRecord record = Definitions.GetBuilding(turret.Definition);
        float range = SimMath.Max(0.5f, record.WeaponRange * ShotFactorAt(turret.Position, turret.Side));
        int damage = SimMath.Max(1, record.WeaponDamage);
        float interval = SimMath.Max(0.05f, record.ShotInterval);

        UnitState? target = NearestVisibleEnemyUnit(turret.Side, turret.Position, range, fightersOnly: false);
        // A balloon over its head is better than nothing.
        Links.GoodsLink? balloon = target == null && _links.Count > 0 ? NearestEnemyBalloon(turret.Side, turret.Position, range) : null;
        weapon.Target = target?.Id ?? balloon?.Id ?? EntityId.None;
        Vector3 aim = target != null ? target.Position + _turretAim : balloon != null ? PlaceOf(balloon) : default;
        GoodsContext at = new(turret.Id, turret.Position) { Reach = GoodsReach.InTray };
        if (record.Magazine > 0)
        {
            if (!weapon.Target.IsNone && weapon.ShotCooldown <= 0f && speed > 0f)
            {
                weapon.ShotsLeft--;
                weapon.ShotCooldown = interval;
                ResolveShot(TurretShot(turret, weapon.Target, aim, record, damage));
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
        if (weapon.Target.IsNone || weapon.OutOfAmmo || weapon.ShotCooldown > 0f || speed <= 0f)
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
        ResolveShot(TurretShot(turret, weapon.Target, aim, record, damage));
    }

    private static Shot TurretShot(BuildingState turret, EntityId target, Vector3 aim, BuildingRecord record, int damage) => new()
    {
        Shooter = turret.Id,
        Side = turret.Side,
        From = turret.Position,
        Muzzle = turret.Position + _turretMuzzle,
        Target = target,
        Aim = aim,
        Damage = damage,
        Blast = record.WeaponBlast,
    };

    /// <summary>The nearest visible enemy Unit that can be hit (only those that fight or help those who do with <paramref name="fightersOnly"/>) whose edge is within <paramref name="range"/>; no other than <paramref name="only"/> when that is given.</summary>
    private UnitState? NearestVisibleEnemyUnit(SideId side, Vector3 from, float range, bool fightersOnly, EntityId only = default)
    {
        if (IsInPort(from))
        {
            return null;
        }

        UnitState? nearest = null;
        float best = float.MaxValue;
        foreach (UnitState candidate in _units)
        {
            if (IsFarBeyond(range + candidate.CollisionRadius, candidate.Position, from) || !candidate.CanBeHit || (!only.IsNone && candidate.Id != only) || (fightersOnly && !candidate.DrawsFire) || !IsHostile(candidate, side))
            {
                continue;
            }

            float distance = UnitEdgeDistance(candidate, from);
            if (distance > range + 0.05f || distance >= best || !IsVisibleTo(side, candidate.Id) || !MayHarm(EntityId.None, from, candidate))
            {
                continue;
            }

            best = distance;
            nearest = candidate;
        }

        return nearest;
    }

    /// <summary>
    /// True when <paramref name="target"/> is more than <paramref name="reach"/> away, by more than what a shot is allowed or rounding can add. Nearly
    /// everything in a large match is, and every fighter and turret looks for a target in every tick, so they ask this before all else.
    /// </summary>
    private static bool IsFarBeyond(float reach, Vector3 target, Vector3 from)
    {
        const float margin = 0.1f;
        float dx = target.X - from.X;
        float dz = target.Z - from.Z;
        return dx * dx + dz * dz > (reach + margin) * (reach + margin);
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
    /// Fires one <paramref name="shot"/> at its target, or at the enemy Hero standing as a wall in its way:
    /// reveals a shooter on High ground, or one that woods or rock hide, to the target's Side, rolls an uphill miss and then the target's
    /// shield, deals the damage on a hit and records a <see cref="ShotFired"/> event.
    /// </summary>
    private void ResolveShot(Shot shot)
    {
        if (!TryGetTarget(shot.Target, out TargetShape shape))
        {
            return;
        }

        if (WallAcross(shot.Side, shot.From, shape.Center, shot.Target, out Vector3 crossing) is UnitState wall && TryGetTarget(wall.Id, out TargetShape wallShape))
        {
            shape = wallShape;
            shot = shot with { Target = wall.Id, Aim = crossing with { Y = shot.Aim.Y } };
        }

        MapTerrain? terrain = Map?.Terrain;
        MatchRulesRecord rules = Definitions.Rules;
        if (rules.HighGroundRevealSeconds > 0f && ((terrain != null && terrain.IsHighGroundOver(shot.From, shape.Center)) || Fog.IsHiddenByFill(shape.Side, shot.Shooter, shape.Center)))
        {
            Fog.Reveal(shape.Side, shot.Shooter, rules.HighGroundRevealSeconds);
        }

        float missChance = IsUphillCliffShot(terrain, shot.From, shape.Center) ? SimMath.Clamp(rules.UphillMissChance, 0f, 1f) : 0f;
        ShotResult result = Roll(missChance) ? ShotResult.Missed
            : shot.Blast is { } bursting && Roll(bursting.ScatterChance) ? ShotResult.Scattered
            : Roll(ShieldBlockChanceOf(shot.Target)) ? ShotResult.Blocked
            : ShotResult.Hit;
        if (shot.Blast is BlastRecord blast && result != ShotResult.Missed)
        {
            Burst(shot, shape, blast, result);
            return;
        }

        _tickEvents.Add(new ShotFired(_tick, shot.Side, shot.Muzzle, shot.Shooter, shot.Target, shot.Aim, result));
        if (result == ShotResult.Hit)
        {
            bool landed = DealDamage(shot.Target, shot.Damage, shot.Shooter);
            DrainMagazine(shot.Shooter, shot.Target);
            if (landed)
            {
                GiveHitConditions(shot.Shooter, shot.Target);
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
    /// rules themselves deal (from <see cref="EntityId.None"/>) is dealt as it is. With combat off, or while a court forbids attacks, no Side's damage reaches another's, a Cranked building's explosion included.
    /// False when the hit does nothing: because of that, because time stands still there, because a Hero turned it away (<see cref="Riposte"/>), because its target is in flight, or because one of them is in a port.
    /// </summary>
    /// <param name="by">The Side it comes from, when the source may be gone; the source's own otherwise.</param>
    private bool DealDamage(EntityId target, int amount, EntityId source, SideId? by = null)
    {
        if (_stoppedTimes.Count > 0 && IsStopped(target))
        {
            return false;
        }

        if ((Mode.IsCombatOff || IsTruce) && !source.IsNone && (by ?? SideOf(source)) is SideId from && SideOf(target) != from)
        {
            return false;
        }

        if (IsKeptByPort(source, target) || (!source.IsNone && !MayHarm(source, null, _unitsById.GetValueOrDefault(target))))
        {
            return false;
        }

        if (!source.IsNone && SideOf(source) != SideOf(target))
        {
            NoteAttack(source);
        }

        amount = DamageWithBonuses(amount, source, target, by);
        if (_unitsById.TryGetValue(target, out UnitState? unit) && unit.IsAlive)
        {
            if (unit.Forced.IsFlight && !source.IsNone)
            {
                return false;
            }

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
            if (toHp > 0)
            {
                NoteHarmInGlade(unit);
            }

            ForfeitPassage(source, unit.Side);
            NoteAttacker(unit, source, attacker);
            NoteHitOnPeople(target, attacker);
            NoteFight(attacker, unit.Side, unit.Position);
            Carts.CartState? pulled = _fleet?.CartOf(target);
            NoteHarmOnRoad(pulled == null || toHp <= 0 ? null : attacker, unit.Side);
            if (DamageUnit(target, toHp, mayLieWounded: true))
            {
                NotePullerKilled(attacker, pulled);
                if (unit.IsWounded)
                {
                    unit.Hurt!.NoteDownedBy(attacker, source);
                }
                else
                {
                    NoteDefeated(attacker, unit);
                    RewardDefeat(source, unit);
                }
            }
            else if (!source.IsNone && toHp > 0)
            {
                HurtInFight(unit);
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
            ForfeitPassage(source, building.Side);
            NoteHitOnPeople(target, attacker);
            NoteFight(attacker, building.Side, building.Position);
            amount = LayLowSettlement(building, amount);
            NoteHarmOnRoad(ShelfOf(building) == null || amount <= 0 ? null : attacker, building.Side);
            DamageBuilding(target, amount, by: attacker, source: source);
            NoteDeedBy(attacker, building.Side, DeedKind.HaveBuildingDamaged, amount > 0 ? 1 : 0, of: attacker is SideId one ? (int)one + 1 : 0, what: target.Value);
            _tickEvents.Add(new EntityDamaged(_tick, building.Side, building.Position, target, source, amount, building.Hp));
            StealWithHit(source, target, building.Side, building.Position);
            NotePrick(building, source, amount);
            if (IsHq(building) && !building.IsUnderConstruction && amount > 0)
            {
                _tickEvents.Add(new HqDamaged(_tick, building.Side, building.Position, target, amount));
            }
        }
        else if (!DamageCart(target, amount, source))
        {
            DamageBalloon(target, amount, source);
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
            : _buildingsById.TryGetValue(source, out BuildingState? building) ? building.Side : _fleet?.Find(source)?.Side ?? FlyingBalloon(source)?.Side;

    /// <summary>One shot: who fires it, from where they stand and where it leaves the weapon, and what at.</summary>
    private readonly record struct Shot
    {
        public required EntityId Shooter { get; init; }
        public required SideId Side { get; init; }
        public required Vector3 From { get; init; }
        public required Vector3 Muzzle { get; init; }
        public required EntityId Target { get; init; }
        public required Vector3 Aim { get; init; }
        public required int Damage { get; init; }
        public BlastRecord? Blast { get; init; }
    }
}
