using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Units' weapons in the match: Attack Orders on any enemy Unit or building, by shots or in melee,
/// and for weapons that pick targets by themselves idle fire at enemies in range that do so too, and
/// Attack-move; for those with a Magazine, running empty and Auto-rearm. Each armed Unit runs this
/// in its slot of the Side phase.
/// </summary>
public sealed partial class Match
{
    /// <summary>Gives Unit <paramref name="id"/> an Attack Order on Unit or building <paramref name="target"/>.</summary>
    private CombatOrderRejection Attack(EntityId id, EntityId target, bool matchEnded = false)
    {
        if (!_unitsById.TryGetValue(id, out UnitState? unit) || !unit.IsAlive || unit.Weapon == null)
        {
            return CombatOrderRejection.CannotAttack;
        }

        return Attack(unit, unit.Weapon, target, matchEnded);
    }

    /// <summary>Turns Unit <paramref name="id"/>'s Auto-rearm on or off; false for one without a Magazine or a Pack to fill.</summary>
    private bool SetAutoRearm(EntityId id, bool enabled)
    {
        if (!_unitsById.TryGetValue(id, out UnitState? unit) || unit.Weapon is not WeaponState weapon || !CanRearm(unit))
        {
            return false;
        }

        weapon.AutoRearm = enabled;
        return true;
    }

    /// <summary>Sets Unit <paramref name="id"/>'s Ammo outright, up to its Magazine: staging and tests.</summary>
    public void SetAmmo(EntityId id, int ammo)
    {
        if (_unitsById.TryGetValue(id, out UnitState? unit) && unit.Weapon != null)
        {
            unit.Weapon.Ammo = ammo;
        }
    }

    /// <summary>
    /// Starts an Attack-move for Unit <paramref name="id"/> along a validated path, replacing its
    /// Orders: a Unit whose weapon picks targets fights on the way, one that helps those who fight keeps behind them, any other only moves.
    /// </summary>
    private void StartAttackMove(EntityId id, Vector3 destination, Vector3[]? path, float stoppingDistance)
    {
        StartMove(id, destination, path, stoppingDistance);
        BeginEscort(id, destination, stoppingDistance);
        BeginAttackMove(id, destination, stoppingDistance);
    }

    /// <summary>Makes Unit <paramref name="id"/>'s current Order an Attack-move to <paramref name="destination"/>; it is already walking there. Only a move for one whose weapon picks no targets, or that drums.</summary>
    private void BeginAttackMove(EntityId id, Vector3 destination, float stoppingDistance)
    {
        if (!_unitsById.TryGetValue(id, out UnitState? unit) || unit.Weapon is not { PicksTargets: true } combat || unit.Hero is { IsDrumming: true })
        {
            return;
        }

        combat.ClearOrder();
        combat.AttackMovePoint = destination;
        combat.AttackMoveStoppingDistance = stoppingDistance;
        combat.AttackMoveHalted = false;
        combat.Order = CombatOrder.AttackMoving;
    }

    /// <summary>
    /// Drops the weapon's Order for a move. One that picks targets holds its fire until the Unit
    /// arrives; one that doesn't has nothing to hold.
    /// </summary>
    private static void HoldFireForMove(WeaponState combat)
    {
        combat.ClearOrder();
        combat.Order = combat.PicksTargets ? CombatOrder.Moving : CombatOrder.Idle;
    }

    /// <summary>True when the Unit's weapon may pick a target now: it does so by itself, and the Unit neither carries out an Order, nor drums, nor breaks a building (<see cref="GutBuilding"/>). One driven out of its Shelter defends itself while it waits for another place. A neutral one attacks only for its goal.</summary>
    private static bool MayPickTarget(UnitState unit, WeaponState combat) =>
        combat.PicksTargets && unit.Neutral == null && unit.Ring != RingKind.WhiteStones && combat.Order == CombatOrder.Idle && (!unit.IsWorking || unit.Refuge is { Building.IsNone: true }) && unit.Hero is not ({ IsDrumming: true } or { IsGutting: true });

    private bool IsAutoFiring(UnitState unit, WeaponState combat)
    {
        return unit.IsAlive && MayPickTarget(unit, combat) && combat.CanStrike
            && NearestVisibleEnemyUnit(unit.Side, unit.Position, combat.WeaponRange, fightersOnly: true, OpponentOf(unit)) != null;
    }

    private float RangeToleranceOf(WeaponState combat) => combat.IsRanged ? Definitions.Rules.WeaponRangeTolerance : Definitions.Rules.MeleeRangeTolerance;

    private float AttackStoppingDistanceOf(WeaponState combat) =>
        combat.IsRanged ? Definitions.Rules.CombatStoppingDistance : Definitions.Rules.MeleeStopDistance;

    private float AttackRepathSecondsOf(WeaponState combat) =>
        combat.IsRanged ? Definitions.Rules.CombatRepathSeconds : Definitions.Rules.WorkerRepathSeconds;

    private CombatOrderRejection Attack(UnitState unit, WeaponState combat, EntityId target, bool matchEnded)
    {
        if (matchEnded)
        {
            return CombatOrderRejection.MatchEnded;
        }

        if (unit.Hero is { IsDrumming: true })
        {
            return CombatOrderRejection.Drumming;
        }

        if (!TryGetTarget(target, out TargetShape shape))
        {
            return CombatOrderRejection.InvalidTarget;
        }

        if (!combat.IsRanged && FlyingBalloon(target) != null)
        {
            return CombatOrderRejection.TargetUnreachable;
        }

        if (AreAllies(shape.Side, unit.Side))
        {
            return CombatOrderRejection.FriendlyTarget;
        }

        if (!Fog.CanTarget(unit.Side, target))
        {
            return CombatOrderRejection.TargetNotVisible;
        }

        if (!MayAttack(unit, target))
        {
            return CombatOrderRejection.Challenged;
        }

        Vector3 point = unit.Position;
        Vector3[]? path = null;
        bool inRange = shape.DistanceToEdge(unit.Position) <= combat.WeaponRange + RangeToleranceOf(combat);
        if (!inRange && !TryFindAttackPoint(unit, shape, combat.WeaponRange, out point, out path))
        {
            return CombatOrderRejection.TargetUnreachable;
        }

        if (!combat.CanStrike && !combat.AutoRearm)
        {
            return CombatOrderRejection.MagazineEmpty;
        }

        // A valid Attack Order replaces any earlier Order, a Rearm trip or work included.
        ClearOrders(unit);
        if (RanDry(unit, combat) && (unit.Pack == null ? BeginRearming(unit, combat, target) || !combat.CanStrike : TryBeginSupplyTrip(unit, combat, target)))
        {
            return CombatOrderRejection.None;
        }

        combat.Target = CombatTarget.Live(target);
        combat.Order = CombatOrder.Attacking;
        if (inRange)
        {
            unit.Mover.Stop(this);
        }
        else
        {
            unit.Mover.TryMoveToValidated(this, point, path, AttackStoppingDistanceOf(combat));
        }

        return CombatOrderRejection.None;
    }

    private void TickCombat(UnitState unit, WeaponState combat)
    {
        switch (combat.Order)
        {
            case CombatOrder.Idle:
                TickCombatIdle(unit, combat);
                break;
            case CombatOrder.Moving:
                if (!unit.Mover.IsMoving || unit.Mover.HasReachedDestination())
                {
                    combat.Order = CombatOrder.Idle;
                }

                break;
            case CombatOrder.Attacking:
                TickAttacking(unit, combat);
                break;
            case CombatOrder.Rearming:
                TickRearming(unit, combat);
                break;
            case CombatOrder.WaitingForAmmo:
                TickWaitingForAmmo(unit, combat);
                break;
            case CombatOrder.AttackMoving:
                TickAttackMoving(unit, combat);
                break;
            case CombatOrder.Charging when combat.Charge is ChargeState charge:
                TickCharging(unit, combat, charge);
                break;
        }
    }

    private void TickCombatIdle(UnitState unit, WeaponState combat)
    {
        if (!MayPickTarget(unit, combat))
        {
            FightBackOnRaid(unit, combat);
            return;
        }

        // An Idle Unit whose weapon picks targets fires at enemies in range that would do the same.
        UnitState? target = NearestVisibleEnemyUnit(unit.Side, unit.Position, combat.WeaponRange, fightersOnly: true, OpponentOf(unit));
        if (target == null)
        {
            if (combat.Charge is ChargeState charge)
            {
                TryStartCharge(unit, combat, charge);
            }

            return;
        }

        if (RanDry(unit, combat))
        {
            if (unit.Pack != null)
            {
                GoOnWithoutShots(unit, combat, EntityId.None, resumeAttackMove: false);
            }
            else if (combat.AutoRearm)
            {
                BeginRearming(unit, combat, EntityId.None);
            }

            return;
        }

        FaceUnit(unit.Id, target.Position);
        if (combat.ShotCooldown <= 0f)
        {
            FireShot(unit, combat, target.Id);
            if (!combat.IsLoaded)
            {
                HandleEmptyMagazine(unit, combat, EntityId.None, resumeAttackMove: false);
            }
        }
    }

    private void TickAttacking(UnitState unit, WeaponState combat)
    {
        if (OpponentOf(unit) is { IsNone: false } opponent)
        {
            // It may have come back to an old target, as after Rearming.
            TurnToOpponent(unit, opponent);
        }

        EntityId target = combat.Target.Id;
        if (!combat.Target.IsLive || !TryGetTarget(target, out TargetShape shape))
        {
            // A target that went inside a building or took to the air got away; it is not destroyed.
            combat.Target = !combat.Target.IsLive ? combat.Target
                : IsInsideBuilding(target) || IsInFlight(target) || _unitsById.GetValueOrDefault(target) is { IsAlive: true } ? CombatTarget.None
                : new CombatTarget(target, TargetStatus.Destroyed);
            unit.Mover.Stop(this);
            combat.Order = CombatOrder.Idle;
            return;
        }

        if (TryFollowIntoTheWoods(unit, combat, target, shape))
        {
            return;
        }

        bool isInRange = shape.DistanceToEdge(unit.Position) <= combat.WeaponRange + RangeToleranceOf(combat);
        if (!Fog.CanTarget(unit.Side, target) || IsAtPeace(target) || !MayHarm(unit.Id, null, _unitsById.GetValueOrDefault(target)) || (isInRange && IsInPort(unit.Position)))
        {
            combat.Target = CombatTarget.None;
            unit.Mover.Stop(this);
            combat.Order = CombatOrder.Idle;
            return;
        }

        if (RanDry(unit, combat))
        {
            combat.Target = CombatTarget.None;
            HandleEmptyMagazine(unit, combat, target, resumeAttackMove: false);
            return;
        }

        if (isInRange)
        {
            if (unit.Mover.IsMoving)
            {
                unit.Mover.Stop(this);
            }

            FaceUnit(unit.Id, shape.Center);
            if (combat.ShotCooldown <= 0f)
            {
                FireShot(unit, combat, target);
                bool targetAlive = TryGetTarget(target, out _);
                if (!combat.IsLoaded)
                {
                    combat.Target = CombatTarget.None;
                    HandleEmptyMagazine(unit, combat, targetAlive ? target : EntityId.None, resumeAttackMove: false);
                }
                else if (!targetAlive)
                {
                    combat.Target = new CombatTarget(target, TargetStatus.Destroyed);
                    combat.Order = CombatOrder.Idle;
                }
            }

            return;
        }

        if (!unit.Mover.IsMoving || unit.RepathCooldown <= 0f)
        {
            unit.RepathCooldown = AttackRepathSecondsOf(combat);
            if (TryFindAttackPoint(unit, shape, combat.WeaponRange, out Vector3 point, out Vector3[]? path))
            {
                unit.Mover.TryMoveToValidated(this, point, path, AttackStoppingDistanceOf(combat));
            }
            else
            {
                combat.Target = CombatTarget.None;
                unit.Mover.Stop(this);
                combat.Order = CombatOrder.Idle;
            }
        }
    }

    /// <summary>
    /// Where woods or rock fields hide what is behind them a target is soon out of sight, and would get away at every corner if its attackers stopped. So
    /// <paramref name="unit"/> goes on to where it was last seen and fights whom it meets. False when it still sees the target, or can't get there.
    /// </summary>
    private bool TryFollowIntoTheWoods(UnitState unit, WeaponState combat, EntityId target, TargetShape shape)
    {
        if (!Fog.IsSightBlockedByFills || unit.Neutral != null || Fog.CanTarget(unit.Side, target)
            || !unit.Mover.TryValidateDestination(this, shape.Center, out Vector3 lastSeen, out Vector3[]? path))
        {
            return false;
        }

        // Its other Orders still come after that.
        HoldFireForMove(combat);
        unit.Mover.TryMoveToValidated(this, lastSeen, path, AttackStoppingDistanceOf(combat));
        BeginAttackMove(unit.Id, lastSeen, AttackStoppingDistanceOf(combat));
        return true;
    }

    private void TickAttackMoving(UnitState unit, WeaponState combat)
    {
        if (combat.Charge is ChargeState charge && TickAttackMoveCharge(unit, combat, charge))
        {
            return;
        }

        EntityId target = FindAttackMoveTarget(unit, combat.WeaponRange + RangeToleranceOf(combat), out Vector3 targetCenter);
        if (!target.IsNone)
        {
            EngageOnAttackMove(unit, combat, target, targetCenter);
            return;
        }

        if (combat.AttackMoveHalted)
        {
            combat.AttackMoveHalted = false;
            if (unit.Mover.TryValidateDestination(this, combat.AttackMovePoint, out Vector3 sampled, out Vector3[]? path, waitsAtGates: true)
                && unit.Mover.TryMoveToValidated(this, sampled, path, combat.AttackMoveStoppingDistance))
            {
                return;
            }

            unit.Mover.Stop(this);
            combat.Order = CombatOrder.Idle;
            return;
        }

        if (!unit.Mover.IsMoving || unit.Mover.HasReachedDestination())
        {
            combat.Order = CombatOrder.Idle;
        }
    }

    private void EngageOnAttackMove(UnitState unit, WeaponState combat, EntityId target, Vector3 targetCenter)
    {
        if (RanDry(unit, combat))
        {
            StopAttackMoveWithEmptyMagazine(unit, combat);
            return;
        }

        if (unit.Mover.IsMoving)
        {
            unit.Mover.Stop(this);
        }

        combat.AttackMoveHalted = true;
        FaceUnit(unit.Id, targetCenter);
        if (combat.ShotCooldown > 0f)
        {
            return;
        }

        FireShot(unit, combat, target);
        if (!combat.IsLoaded)
        {
            StopAttackMoveWithEmptyMagazine(unit, combat);
        }
    }

    /// <summary>
    /// The Magazine ran empty mid-Attack-move: with Auto-rearm on the unit Rearms and then carries on
    /// with the Attack-move; with it off it drops the Attack-move and waits for a new Order.
    /// </summary>
    private void StopAttackMoveWithEmptyMagazine(UnitState unit, WeaponState combat)
    {
        combat.AttackMoveHalted = false;
        HandleEmptyMagazine(unit, combat, EntityId.None, resumeAttackMove: true);
    }

    /// <summary>
    /// What an Attack-moving unit fights: the visible enemy in weapon range with the highest priority
    /// (Units that pick targets by themselves, then finished Turrets, then other Units, then other buildings), nearest first.
    /// </summary>
    private EntityId FindAttackMoveTarget(UnitState unit, float range, out Vector3 center)
    {
        EntityId best = EntityId.None;
        int bestPriority = int.MaxValue;
        float bestDistance = float.MaxValue;
        Vector3 bestCenter = Vector3.Zero;
        if (IsInPort(unit.Position))
        {
            center = bestCenter;
            return best;
        }

        foreach (UnitState candidate in _units)
        {
            if (!IsFarBeyond(range + candidate.CollisionRadius, candidate.Position, unit.Position) && candidate.CanBeHit && IsHostile(candidate, unit.Side))
            {
                Consider(candidate.Id, candidate.Position, AttackMovePriorityOf(candidate), UnitEdgeDistance(candidate, unit.Position));
            }
        }

        foreach (BuildingState candidate in _buildings)
        {
            if (!IsFarBeyond(range + ((candidate.Footprint.X + candidate.Footprint.Y) / 2f), candidate.Position, unit.Position) && candidate.IsAlive && IsHostile(candidate, unit.Side) && !IsThereToTake(candidate))
            {
                Consider(candidate.Id, candidate.Position, AttackMovePriorityOf(candidate), DistanceToEdge(candidate, unit.Position));
            }
        }

        foreach (Links.GoodsLink link in _links)
        {
            if (unit.Weapon!.IsRanged && link is { Kind: LinkKind.Balloon, IsMoving: true } && IsHostile(link, unit.Side))
            {
                Vector3 at = PlaceOf(link);
                Consider(link.Id, at, 2, Movement.UnitMover.FlatDistance(at, unit.Position));
            }
        }

        center = bestCenter;
        return best;

        void Consider(EntityId id, Vector3 at, int priority, float distance)
        {
            if (priority > bestPriority || distance > range || !MayAttack(unit, id)
                || (priority == bestPriority && distance >= bestDistance) || !IsVisibleTo(unit.Side, id))
            {
                return;
            }

            best = id;
            bestCenter = at;
            bestPriority = priority;
            bestDistance = distance;
        }
    }

    /// <summary>An Attack-move's priority for an enemy, lowest first: Units that pick targets, finished Turrets, other Units, other buildings.</summary>
    private static int AttackMovePriorityOf(UnitState candidate) => candidate.DrawsFire ? 0 : 2;

    private static int AttackMovePriorityOf(BuildingState candidate) => candidate.Turret != null && !candidate.IsUnderConstruction ? 1 : 3;

    private void StopAndWait(UnitState unit, WeaponState combat, CombatStop reason)
    {
        combat.RearmStation = EntityId.None;
        combat.Target = CombatTarget.None;
        combat.ResumeTarget = EntityId.None;
        combat.Stop = reason;
        combat.Order = CombatOrder.Idle;
        unit.Mover.Stop(this);
        _tickEvents.Add(new CombatStopped(_tick, unit.Side, unit.Position, unit.Id, reason));
    }

    /// <summary>
    /// The Magazine just ran empty. With Auto-rearm on the unit goes to Rearm, keeping
    /// <paramref name="targetToResume"/> or (with <paramref name="resumeAttackMove"/>) its Attack-move
    /// as the next thing to do; with it off, or with no Munitions Factory, it stops and drops its queue. One with a Pack goes on instead (<see cref="GoOnWithoutShots"/>).
    /// </summary>
    private void HandleEmptyMagazine(UnitState unit, WeaponState combat, EntityId targetToResume, bool resumeAttackMove)
    {
        combat.DropCharge();
        if (unit.Pack != null)
        {
            GoOnWithoutShots(unit, combat, targetToResume, resumeAttackMove);
            return;
        }

        if (!combat.AutoRearm)
        {
            unit.Queue.Clear();
            StopAndWait(unit, combat, CombatStop.MagazineEmpty);
            return;
        }

        if (resumeAttackMove)
        {
            unit.Queue.Prepend(new QueuedOrder(UnitOrderKind.AttackMove, combat.AttackMovePoint, EntityId.None, combat.AttackMoveStoppingDistance));
        }

        if (!BeginRearming(unit, combat, targetToResume))
        {
            unit.Queue.Clear();
        }
    }

    /// <summary>One shot, or one strike in melee: a strike needs no Good, never misses and gives no shot to see.</summary>
    private void FireShot(UnitState unit, WeaponState combat, EntityId target)
    {
        if (!combat.CanStrike || !TryGetTarget(target, out TargetShape shape))
        {
            return;
        }

        combat.ShotCooldown = combat.ShotInterval;
        NoteStrike(unit, target);
        NoteAttack(unit.Id);
        int damage = combat.DamagePerShot + TakeHitBonus(unit, target);
        if (!combat.IsRanged)
        {
            bool landed = DealDamage(target, damage, unit.Id);
            DrainMagazine(unit.Id, target);
            if (landed)
            {
                GiveHitConditions(unit.Id, target);
            }

            DieByOwnStrike(unit);
            return;
        }

        if (combat.HasMagazine && unit.Neutral == null && !RollFreeShot(unit))
        {
            combat.Ammo--;
        }

        ResolveShot(new Shot
        {
            Shooter = unit.Id,
            Side = unit.Side,
            From = unit.Position,
            Muzzle = unit.Position + _unitMuzzle,
            Target = target,
            Aim = FlyingBalloon(target) is Links.GoodsLink balloon ? PlaceOf(balloon) : shape.Center + _unitAim,
            Damage = damage,
            Blast = Definitions.GetUnit(unit.Definition).Weapon?.Blast,
        });
    }
}
