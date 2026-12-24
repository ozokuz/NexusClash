using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Robots' weapons in the match: Attack Orders on any enemy Robot or building, by shots or in melee,
/// and for weapons that pick targets by themselves idle fire at enemies in range that do so too, and
/// Attack-move; for those with a Magazine, running empty and Auto-rearm. Each armed Robot runs this
/// in its slot of the Side phase.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far past its range a melee strike still lands, in metres.</summary>
    private const float MeleeRangeTolerance = 0.15f;

    /// <summary>Gives Robot <paramref name="id"/> an Attack Order on Robot or building <paramref name="target"/>.</summary>
    private CombatOrderRejection Attack(EntityId id, EntityId target, bool matchEnded = false)
    {
        if (!_robotsById.TryGetValue(id, out RobotState? robot) || !robot.IsAlive || robot.Weapon == null)
        {
            return CombatOrderRejection.CannotAttack;
        }

        return Attack(robot, robot.Weapon, target, matchEnded);
    }

    /// <summary>Turns Robot <paramref name="id"/>'s Auto-rearm on or off; false for one without a Magazine.</summary>
    private bool SetAutoRearm(EntityId id, bool enabled)
    {
        if (!_robotsById.TryGetValue(id, out RobotState? robot) || robot.Weapon is not { HasMagazine: true } weapon)
        {
            return false;
        }

        weapon.AutoRearm = enabled;
        return true;
    }

    /// <summary>Sets Robot <paramref name="id"/>'s Ammo outright, up to its Magazine: staging and tests.</summary>
    public void SetAmmo(EntityId id, int ammo)
    {
        if (_robotsById.TryGetValue(id, out RobotState? robot) && robot.Weapon != null)
        {
            robot.Weapon.Ammo = ammo;
        }
    }

    /// <summary>
    /// Starts an Attack-move for Robot <paramref name="id"/> along a validated path, replacing its
    /// Orders: a Robot whose weapon picks targets fights on the way, any other only moves.
    /// </summary>
    private void StartAttackMove(EntityId id, Vector3 destination, Vector3[]? path, float stoppingDistance)
    {
        StartMove(id, destination, path, stoppingDistance);
        BeginAttackMove(id, destination, stoppingDistance);
    }

    /// <summary>Makes Robot <paramref name="id"/>'s current Order an Attack-move to <paramref name="destination"/>; it is already walking there. Only a move for one whose weapon picks no targets.</summary>
    private void BeginAttackMove(EntityId id, Vector3 destination, float stoppingDistance)
    {
        if (!_robotsById.TryGetValue(id, out RobotState? robot) || robot.Weapon is not { PicksTargets: true } combat)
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
    /// Drops the weapon's Order for a move. One that picks targets holds its fire until the Robot
    /// arrives; one that doesn't has nothing to hold.
    /// </summary>
    private static void HoldFireForMove(WeaponState combat)
    {
        combat.ClearOrder();
        combat.Order = combat.PicksTargets ? CombatOrder.Moving : CombatOrder.Idle;
    }

    /// <summary>True when the Robot's weapon may pick a target now: it does so by itself, and the Robot isn't carrying out any Order.</summary>
    private static bool MayPickTarget(RobotState robot, WeaponState combat) =>
        combat.PicksTargets && combat.Order == CombatOrder.Idle && !robot.IsWorking;

    private bool IsAutoFiring(RobotState robot, WeaponState combat)
    {
        return robot.IsAlive && MayPickTarget(robot, combat) && combat.IsLoaded
            && NearestVisibleEnemyRobot(robot.Side, robot.Position, combat.WeaponRange, fightersOnly: true) != null;
    }

    private float RangeToleranceOf(WeaponState combat) => combat.HasMagazine ? Definitions.Rules.WeaponRangeTolerance : MeleeRangeTolerance;

    private float AttackStoppingDistanceOf(WeaponState combat) =>
        combat.HasMagazine ? Definitions.Rules.CombatStoppingDistance : Definitions.Rules.MeleeStopDistance;

    private float AttackRepathSecondsOf(WeaponState combat) =>
        combat.HasMagazine ? Definitions.Rules.CombatRepathSeconds : Definitions.Rules.WorkerRepathSeconds;

    private CombatOrderRejection Attack(RobotState robot, WeaponState combat, EntityId target, bool matchEnded)
    {
        if (matchEnded)
        {
            return CombatOrderRejection.MatchEnded;
        }

        if (!TryGetTarget(target, out TargetShape shape))
        {
            return CombatOrderRejection.InvalidTarget;
        }

        if (MatchFormats.AreAllies(Settings.Format, shape.Side, robot.Side))
        {
            return CombatOrderRejection.FriendlyTarget;
        }

        if (!Fog.CanTarget(robot.Side, target))
        {
            return CombatOrderRejection.TargetNotVisible;
        }

        Vector3 point = robot.Position;
        Vector3[]? path = null;
        bool inRange = shape.DistanceToEdge(robot.Position) <= combat.WeaponRange + RangeToleranceOf(combat);
        if (!inRange && !TryFindAttackPoint(robot, shape, combat.WeaponRange, out point, out path))
        {
            return CombatOrderRejection.TargetUnreachable;
        }

        if (!combat.IsLoaded && !combat.AutoRearm)
        {
            return CombatOrderRejection.MagazineEmpty;
        }

        // A valid Attack Order replaces any earlier Order, a Rearm trip or work included.
        ClearOrders(robot);
        if (!combat.IsLoaded)
        {
            BeginRearming(robot, combat, target);
            return CombatOrderRejection.None;
        }

        combat.Target = CombatTarget.Live(target);
        combat.Order = CombatOrder.Attacking;
        if (inRange)
        {
            robot.Mover.Stop(this);
        }
        else
        {
            robot.Mover.TryMoveToValidated(this, point, path, AttackStoppingDistanceOf(combat));
        }

        return CombatOrderRejection.None;
    }

    private void TickCombat(RobotState robot, WeaponState combat)
    {
        switch (combat.Order)
        {
            case CombatOrder.Idle:
                TickCombatIdle(robot, combat);
                break;
            case CombatOrder.Moving:
                if (!robot.Mover.IsMoving || robot.Mover.HasReachedDestination())
                {
                    combat.Order = CombatOrder.Idle;
                }

                break;
            case CombatOrder.Attacking:
                TickAttacking(robot, combat);
                break;
            case CombatOrder.Rearming:
                TickRearming(robot, combat);
                break;
            case CombatOrder.WaitingForAmmo:
                TickWaitingForAmmo(robot, combat);
                break;
            case CombatOrder.AttackMoving:
                TickAttackMoving(robot, combat);
                break;
        }
    }

    private void TickCombatIdle(RobotState robot, WeaponState combat)
    {
        if (!MayPickTarget(robot, combat))
        {
            return;
        }

        // An Idle Robot whose weapon picks targets fires at enemies in range that would do the same.
        RobotState? target = NearestVisibleEnemyRobot(robot.Side, robot.Position, combat.WeaponRange, fightersOnly: true);
        if (target == null)
        {
            return;
        }

        if (!combat.IsLoaded)
        {
            if (combat.AutoRearm)
            {
                BeginRearming(robot, combat, EntityId.None);
            }

            return;
        }

        FaceRobot(robot.Id, target.Position);
        if (combat.ShotCooldown <= 0f)
        {
            FireShot(robot, combat, target.Id);
            if (!combat.IsLoaded)
            {
                HandleEmptyMagazine(robot, combat, EntityId.None, resumeAttackMove: false);
            }
        }
    }

    private void TickAttacking(RobotState robot, WeaponState combat)
    {
        EntityId target = combat.Target.Id;
        if (!combat.Target.IsLive || !TryGetTarget(target, out TargetShape shape))
        {
            combat.Target = combat.Target.IsLive ? new CombatTarget(target, TargetStatus.Destroyed) : combat.Target;
            robot.Mover.Stop(this);
            combat.Order = CombatOrder.Idle;
            return;
        }

        if (!Fog.CanTarget(robot.Side, target))
        {
            combat.Target = CombatTarget.None;
            robot.Mover.Stop(this);
            combat.Order = CombatOrder.Idle;
            return;
        }

        if (!combat.IsLoaded)
        {
            combat.Target = CombatTarget.None;
            HandleEmptyMagazine(robot, combat, target, resumeAttackMove: false);
            return;
        }

        if (shape.DistanceToEdge(robot.Position) <= combat.WeaponRange + RangeToleranceOf(combat))
        {
            if (robot.Mover.IsMoving)
            {
                robot.Mover.Stop(this);
            }

            FaceRobot(robot.Id, shape.Center);
            if (combat.ShotCooldown <= 0f)
            {
                FireShot(robot, combat, target);
                bool targetAlive = TryGetTarget(target, out _);
                if (!combat.IsLoaded)
                {
                    combat.Target = CombatTarget.None;
                    HandleEmptyMagazine(robot, combat, targetAlive ? target : EntityId.None, resumeAttackMove: false);
                }
                else if (!targetAlive)
                {
                    combat.Target = new CombatTarget(target, TargetStatus.Destroyed);
                    combat.Order = CombatOrder.Idle;
                }
            }

            return;
        }

        if (!robot.Mover.IsMoving || robot.RepathCooldown <= 0f)
        {
            robot.RepathCooldown = AttackRepathSecondsOf(combat);
            if (TryFindAttackPoint(robot, shape, combat.WeaponRange, out Vector3 point, out Vector3[]? path))
            {
                robot.Mover.TryMoveToValidated(this, point, path, AttackStoppingDistanceOf(combat));
            }
            else
            {
                combat.Target = CombatTarget.None;
                robot.Mover.Stop(this);
                combat.Order = CombatOrder.Idle;
            }
        }
    }

    private void TickAttackMoving(RobotState robot, WeaponState combat)
    {
        EntityId target = FindAttackMoveTarget(robot, combat.WeaponRange + RangeToleranceOf(combat), out Vector3 targetCenter);
        if (!target.IsNone)
        {
            EngageOnAttackMove(robot, combat, target, targetCenter);
            return;
        }

        if (combat.AttackMoveHalted)
        {
            combat.AttackMoveHalted = false;
            if (robot.Mover.TryValidateDestination(this, combat.AttackMovePoint, out Vector3 sampled, out Vector3[]? path)
                && robot.Mover.TryMoveToValidated(this, sampled, path, combat.AttackMoveStoppingDistance))
            {
                return;
            }

            robot.Mover.Stop(this);
            combat.Order = CombatOrder.Idle;
            return;
        }

        if (!robot.Mover.IsMoving || robot.Mover.HasReachedDestination())
        {
            combat.Order = CombatOrder.Idle;
        }
    }

    private void EngageOnAttackMove(RobotState robot, WeaponState combat, EntityId target, Vector3 targetCenter)
    {
        if (!combat.IsLoaded)
        {
            StopAttackMoveWithEmptyMagazine(robot, combat);
            return;
        }

        if (robot.Mover.IsMoving)
        {
            robot.Mover.Stop(this);
        }

        combat.AttackMoveHalted = true;
        FaceRobot(robot.Id, targetCenter);
        if (combat.ShotCooldown > 0f)
        {
            return;
        }

        FireShot(robot, combat, target);
        if (!combat.IsLoaded)
        {
            StopAttackMoveWithEmptyMagazine(robot, combat);
        }
    }

    /// <summary>
    /// The Magazine ran empty mid-Attack-move: with Auto-rearm on the robot Rearms and then carries on
    /// with the Attack-move; with it off it drops the Attack-move and waits for a new Order.
    /// </summary>
    private void StopAttackMoveWithEmptyMagazine(RobotState robot, WeaponState combat)
    {
        combat.AttackMoveHalted = false;
        HandleEmptyMagazine(robot, combat, EntityId.None, resumeAttackMove: true);
    }

    /// <summary>
    /// What an Attack-moving robot fights: the visible enemy in weapon range with the highest priority
    /// (Robots that pick targets by themselves, then finished Turrets, then other Robots, then other buildings), nearest first.
    /// </summary>
    private EntityId FindAttackMoveTarget(RobotState robot, float range, out Vector3 center)
    {
        EntityId best = EntityId.None;
        int bestPriority = int.MaxValue;
        float bestDistance = float.MaxValue;
        Vector3 bestCenter = Vector3.Zero;
        foreach (RobotState candidate in _robots)
        {
            if (candidate.IsAlive && !MatchFormats.AreAllies(Settings.Format, candidate.Side, robot.Side))
            {
                Consider(candidate.Id, candidate.Position, candidate.PicksTargets ? 0 : 2, RobotEdgeDistance(candidate, robot.Position));
            }
        }

        foreach (BuildingState candidate in _buildings)
        {
            if (candidate.IsAlive && !MatchFormats.AreAllies(Settings.Format, candidate.Side, robot.Side))
            {
                int priority = candidate.Turret != null && !candidate.IsUnderConstruction ? 1 : 3;
                Consider(candidate.Id, candidate.Position, priority, DistanceToEdge(candidate, robot.Position));
            }
        }

        center = bestCenter;
        return best;

        void Consider(EntityId id, Vector3 at, int priority, float distance)
        {
            if (priority > bestPriority || distance > range
                || (priority == bestPriority && distance >= bestDistance) || !IsVisibleTo(robot.Side, id))
            {
                return;
            }

            best = id;
            bestCenter = at;
            bestPriority = priority;
            bestDistance = distance;
        }
    }

    private void StopAndWait(RobotState robot, WeaponState combat, CombatStop reason)
    {
        combat.RearmStation = EntityId.None;
        combat.Target = CombatTarget.None;
        combat.ResumeTarget = EntityId.None;
        combat.Stop = reason;
        combat.Order = CombatOrder.Idle;
        robot.Mover.Stop(this);
        _tickEvents.Add(new CombatStopped(_tick, robot.Side, robot.Position, robot.Id, reason));
    }

    /// <summary>
    /// The Magazine just ran empty. With Auto-rearm on the robot goes to Rearm, keeping
    /// <paramref name="targetToResume"/> or (with <paramref name="resumeAttackMove"/>) its Attack-move
    /// as the next thing to do; with it off, or with no Munitions Factory, it stops and drops its queue.
    /// </summary>
    private void HandleEmptyMagazine(RobotState robot, WeaponState combat, EntityId targetToResume, bool resumeAttackMove)
    {
        if (!combat.AutoRearm)
        {
            robot.Queue.Clear();
            StopAndWait(robot, combat, CombatStop.MagazineEmpty);
            return;
        }

        if (resumeAttackMove)
        {
            robot.Queue.Prepend(new QueuedOrder(RobotOrderKind.AttackMove, combat.AttackMovePoint, EntityId.None, combat.AttackMoveStoppingDistance));
        }

        if (!BeginRearming(robot, combat, targetToResume))
        {
            robot.Queue.Clear();
        }
    }

    /// <summary>One shot, or one strike in melee: a strike needs no Good, never misses and gives no shot to see.</summary>
    private void FireShot(RobotState robot, WeaponState combat, EntityId target)
    {
        if (!combat.IsLoaded || !TryGetTarget(target, out TargetShape shape))
        {
            return;
        }

        combat.ShotCooldown = combat.ShotInterval;
        if (!combat.HasMagazine)
        {
            DealDamage(target, combat.DamagePerShot, robot.Id);
            return;
        }

        combat.Ammo--;
        ResolveShot(robot.Id, robot.Side, robot.Position, robot.Position + _robotMuzzle, target, shape.Center + _robotAim, combat.DamagePerShot);
    }
}
