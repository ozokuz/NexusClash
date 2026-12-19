using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Combat robots in the match: idle auto-fire at enemy Combat robots in range, Attack Orders on any
/// enemy Robot or building, Attack-move, Magazines and Rearming at a Munitions Factory from the
/// Side's Ammo, and Auto-rearm. Each Combat robot runs this in its slot of the Side phase.
/// </summary>
public sealed partial class Match
{
    private const float CombatRepathSeconds = 0.35f;
    private const float CombatStoppingDistance = 0.2f;
    private const float RangeTolerance = 0.05f;
    private const float RearmReachTolerance = 0.15f;

    /// <summary>Gives Combat robot <paramref name="id"/> an Attack Order on Robot or building <paramref name="target"/>.</summary>
    public CombatOrderRejection Attack(EntityId id, EntityId target, bool matchEnded = false)
    {
        if (!_robotsById.TryGetValue(id, out RobotState? robot) || !robot.IsAlive || robot.Combat == null)
        {
            return CombatOrderRejection.NotACombatRobot;
        }

        return Attack(robot, robot.Combat, target, matchEnded);
    }

    /// <summary>Gives Combat robot <paramref name="id"/> a Rearm Order at <paramref name="station"/>, or the nearest reachable Munitions Factory when none.</summary>
    public CombatOrderRejection Rearm(EntityId id, EntityId station, bool matchEnded = false)
    {
        if (!_robotsById.TryGetValue(id, out RobotState? robot) || !robot.IsAlive || robot.Combat == null)
        {
            return CombatOrderRejection.NotACombatRobot;
        }

        if (matchEnded)
        {
            return CombatOrderRejection.MatchEnded;
        }

        CombatState combat = robot.Combat;
        if (combat.IsMagazineFull)
        {
            return CombatOrderRejection.MagazineFull;
        }

        EntityId chosen;
        bool inReach;
        Vector3 point = robot.Position;
        Vector3[]? path = null;
        if (!station.IsNone)
        {
            if (!_buildingsById.TryGetValue(station, out BuildingState? factory) || !factory.IsAlive || !IsMunitionsFactory(factory))
            {
                return CombatOrderRejection.NotAMunitionsFactory;
            }

            if (factory.Side != robot.Side)
            {
                return CombatOrderRejection.EnemyMunitionsFactory;
            }

            if (factory.IsUnderConstruction)
            {
                return CombatOrderRejection.MunitionsFactoryUnderConstruction;
            }

            inReach = DistanceToEdge(factory, robot.Position) <= combat.RearmReach + RearmReachTolerance;
            if (!inReach && !TryFindInteractionPoint(robot, factory.Position, factory.Footprint, combat.RearmReach, out point, out path))
            {
                return CombatOrderRejection.MunitionsFactoryUnreachable;
            }

            chosen = station;
        }
        else if (!TryFindNearestMunitionsFactory(robot, combat, out chosen, out inReach, out point, out path))
        {
            return CombatOrderRejection.NoReachableMunitionsFactory;
        }

        combat.Target = CombatTarget.None;
        combat.ResumeTarget = EntityId.None;
        combat.RearmStation = chosen;
        combat.Stop = CombatStop.None;
        combat.Order = CombatOrder.Rearming;
        if (inReach)
        {
            robot.Mover.Stop(this);
            TryReload(robot, combat);
        }
        else
        {
            robot.Mover.TryMoveToValidated(this, point, path, CombatStoppingDistance);
        }

        return CombatOrderRejection.None;
    }

    /// <summary>Sends Combat robot <paramref name="id"/> to Rearm, keeping its current target to attack after; false when no Munitions Factory can be reached.</summary>
    public bool BeginRearm(EntityId id)
    {
        return _robotsById.TryGetValue(id, out RobotState? robot) && robot.IsAlive && robot.Combat != null
            && BeginRearming(robot, robot.Combat, robot.Combat.Target.IsLive ? robot.Combat.Target.Id : EntityId.None);
    }

    /// <summary>Turns Combat robot <paramref name="id"/>'s Auto-rearm on or off; false for a Worker.</summary>
    public bool SetAutoRearm(EntityId id, bool enabled)
    {
        if (!_robotsById.TryGetValue(id, out RobotState? robot) || robot.Combat == null)
        {
            return false;
        }

        robot.Combat.AutoRearm = enabled;
        return true;
    }

    /// <summary>Sets Combat robot <paramref name="id"/>'s Ammo outright, up to its Magazine: staging and tests.</summary>
    public void SetAmmo(EntityId id, int ammo)
    {
        if (_robotsById.TryGetValue(id, out RobotState? robot) && robot.Combat != null)
        {
            robot.Combat.Ammo = ammo;
        }
    }

    /// <summary>
    /// Starts an Attack-move for Robot <paramref name="id"/> along a validated path, replacing its
    /// Orders: a Combat robot fights on the way, a Worker only moves.
    /// </summary>
    public void StartAttackMove(EntityId id, Vector3 destination, Vector3[]? path, float stoppingDistance = 0.5f)
    {
        StartMove(id, destination, path, stoppingDistance);
        BeginAttackMove(id, destination, stoppingDistance);
    }

    /// <summary>Makes Combat robot <paramref name="id"/>'s current Order an Attack-move to <paramref name="destination"/>; it is already walking there.</summary>
    public void BeginAttackMove(EntityId id, Vector3 destination, float stoppingDistance)
    {
        if (!_robotsById.TryGetValue(id, out RobotState? robot) || robot.Combat is not CombatState combat)
        {
            return;
        }

        combat.Target = CombatTarget.None;
        combat.ResumeTarget = EntityId.None;
        combat.RearmStation = EntityId.None;
        combat.Stop = CombatStop.None;
        combat.AttackMovePoint = destination;
        combat.AttackMoveStoppingDistance = stoppingDistance;
        combat.AttackMoveHalted = false;
        combat.Order = CombatOrder.AttackMoving;
    }

    /// <summary>Drops Robot <paramref name="id"/>'s combat Order for a Move.</summary>
    public void CancelCombatOrders(EntityId id)
    {
        if (_robotsById.TryGetValue(id, out RobotState? robot) && robot.Combat != null)
        {
            CancelCombatOrders(robot.Combat);
        }
    }

    /// <summary>True while Combat robot <paramref name="id"/> is idle with Ammo and an enemy Combat robot in range: it fires by itself.</summary>
    public bool IsAutoFiring(EntityId id)
    {
        return _robotsById.TryGetValue(id, out RobotState? robot) && robot.Combat != null && IsAutoFiring(robot, robot.Combat);
    }

    /// <summary>Runs Combat robot <paramref name="id"/>'s combat alone, <paramref name="seconds"/> long: tests and staging.</summary>
    public void TickCombat(EntityId id, bool matchEnded, float seconds = TickRate.TickSeconds)
    {
        if (_robotsById.TryGetValue(id, out RobotState? robot) && robot.IsAlive && robot.Combat != null)
        {
            TickCombat(robot, robot.Combat, matchEnded, seconds);
        }
    }

    private static void CancelCombatOrders(CombatState combat)
    {
        combat.Target = CombatTarget.None;
        combat.ResumeTarget = EntityId.None;
        combat.RearmStation = EntityId.None;
        combat.Stop = CombatStop.None;
        combat.Order = CombatOrder.Moving;
    }

    private bool IsAutoFiring(RobotState robot, CombatState combat)
    {
        return robot.IsAlive && combat.Order == CombatOrder.Idle && combat.Ammo > 0
            && NearestVisibleEnemyRobot(robot.Side, robot.Position, combat.WeaponRange, combatOnly: true) != null;
    }

    private bool IsMunitionsFactory(BuildingState building) => Definitions.GetBuilding(building.Definition).IsMunitionsFactory;

    private CombatOrderRejection Attack(RobotState robot, CombatState combat, EntityId target, bool matchEnded)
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

        if (NodeQueries != null && !NodeQueries.CanTarget(robot.Side, target))
        {
            return CombatOrderRejection.TargetNotVisible;
        }

        Vector3 point = robot.Position;
        Vector3[]? path = null;
        bool inRange = shape.DistanceToEdge(robot.Position) <= combat.WeaponRange + RangeTolerance;
        if (!inRange && !TryFindAttackPoint(robot, shape, combat.WeaponRange, out point, out path))
        {
            return CombatOrderRejection.TargetUnreachable;
        }

        if (combat.Ammo <= 0 && !combat.AutoRearm)
        {
            return CombatOrderRejection.MagazineEmpty;
        }

        // A valid Attack Order replaces any earlier Order, a Rearm trip included.
        combat.RearmStation = EntityId.None;
        combat.ResumeTarget = EntityId.None;
        combat.Stop = CombatStop.None;
        if (combat.Ammo <= 0)
        {
            combat.Target = CombatTarget.None;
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
            robot.Mover.TryMoveToValidated(this, point, path, CombatStoppingDistance);
        }

        return CombatOrderRejection.None;
    }

    private void TickCombat(RobotState robot, CombatState combat, bool matchEnded, float seconds)
    {
        if (matchEnded)
        {
            return;
        }

        if (seconds > 0f)
        {
            if (combat.ShotCooldown > 0f)
            {
                combat.ShotCooldown = SimMath.Max(0f, combat.ShotCooldown - seconds);
            }

            if (combat.RepathCooldown > 0f)
            {
                combat.RepathCooldown = SimMath.Max(0f, combat.RepathCooldown - seconds);
            }
        }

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

    private void TickCombatIdle(RobotState robot, CombatState combat)
    {
        // Idle Combat robots fire at enemy Combat robots in range by themselves.
        RobotState? target = NearestVisibleEnemyRobot(robot.Side, robot.Position, combat.WeaponRange, combatOnly: true);
        if (target == null)
        {
            return;
        }

        if (combat.Ammo <= 0)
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
            if (combat.Ammo <= 0)
            {
                HandleEmptyMagazine(robot, combat, EntityId.None, resumeAttackMove: false);
            }
        }
    }

    private void TickAttacking(RobotState robot, CombatState combat)
    {
        EntityId target = combat.Target.Id;
        if (!combat.Target.IsLive || !TryGetTarget(target, out TargetShape shape))
        {
            combat.Target = combat.Target.IsLive ? new CombatTarget(target, TargetStatus.Destroyed) : combat.Target;
            robot.Mover.Stop(this);
            combat.Order = CombatOrder.Idle;
            return;
        }

        if (NodeQueries != null && !NodeQueries.CanTarget(robot.Side, target))
        {
            combat.Target = CombatTarget.None;
            robot.Mover.Stop(this);
            combat.Order = CombatOrder.Idle;
            return;
        }

        if (combat.Ammo <= 0)
        {
            combat.Target = CombatTarget.None;
            HandleEmptyMagazine(robot, combat, target, resumeAttackMove: false);
            return;
        }

        if (shape.DistanceToEdge(robot.Position) <= combat.WeaponRange + RangeTolerance)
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
                if (combat.Ammo <= 0)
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

        if (!robot.Mover.IsMoving || combat.RepathCooldown <= 0f)
        {
            combat.RepathCooldown = CombatRepathSeconds;
            if (TryFindAttackPoint(robot, shape, combat.WeaponRange, out Vector3 point, out Vector3[]? path))
            {
                robot.Mover.TryMoveToValidated(this, point, path, CombatStoppingDistance);
            }
            else
            {
                combat.Target = CombatTarget.None;
                robot.Mover.Stop(this);
                combat.Order = CombatOrder.Idle;
            }
        }
    }

    private bool TryGetOperationalStation(CombatState combat, out BuildingState station)
    {
        return _buildingsById.TryGetValue(combat.RearmStation, out station!) && station.IsOperational;
    }

    private void TickRearming(RobotState robot, CombatState combat)
    {
        if (!TryGetOperationalStation(combat, out BuildingState station))
        {
            if (!TrySelectAndMoveToMunitionsFactory(robot, combat))
            {
                StopAndWait(robot, combat, CombatStop.NoReachableMunitionsFactory);
            }

            return;
        }

        if (DistanceToEdge(station, robot.Position) <= combat.RearmReach + RearmReachTolerance)
        {
            robot.Mover.Stop(this);
            TryReload(robot, combat);
            return;
        }

        if (!robot.Mover.IsMoving && combat.RepathCooldown <= 0f)
        {
            combat.RepathCooldown = CombatRepathSeconds;
            if (TryFindInteractionPoint(robot, station.Position, station.Footprint, combat.RearmReach, out Vector3 point, out Vector3[]? path))
            {
                robot.Mover.TryMoveToValidated(this, point, path, CombatStoppingDistance);
            }
            else if (!TrySelectAndMoveToMunitionsFactory(robot, combat))
            {
                StopAndWait(robot, combat, CombatStop.MunitionsFactoryUnreachable);
            }
        }
    }

    private void TickWaitingForAmmo(RobotState robot, CombatState combat)
    {
        if (!TryGetOperationalStation(combat, out _))
        {
            if (!TrySelectAndMoveToMunitionsFactory(robot, combat))
            {
                StopAndWait(robot, combat, CombatStop.NoReachableMunitionsFactory);
            }

            return;
        }

        if (IsRearmSatisfied(combat))
        {
            ResumeAfterRearm(robot, combat);
            return;
        }

        if (Goods.Available(robot.Side, GoodsContext.At(robot.Position)).Ammo > 0)
        {
            TryReload(robot, combat);
        }
    }

    private void TickAttackMoving(RobotState robot, CombatState combat)
    {
        EntityId target = FindAttackMoveTarget(robot, combat.WeaponRange, out Vector3 targetCenter);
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

    private void EngageOnAttackMove(RobotState robot, CombatState combat, EntityId target, Vector3 targetCenter)
    {
        if (combat.Ammo <= 0)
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
        if (combat.Ammo <= 0)
        {
            StopAttackMoveWithEmptyMagazine(robot, combat);
        }
    }

    /// <summary>
    /// The Magazine ran empty mid-Attack-move: with Auto-rearm on the robot Rearms and then carries on
    /// with the Attack-move; with it off it drops the Attack-move and waits for a new Order.
    /// </summary>
    private void StopAttackMoveWithEmptyMagazine(RobotState robot, CombatState combat)
    {
        combat.AttackMoveHalted = false;
        HandleEmptyMagazine(robot, combat, EntityId.None, resumeAttackMove: true);
    }

    /// <summary>
    /// What an Attack-moving robot fights: the visible enemy in weapon range with the highest priority
    /// (Combat robots, then finished Turrets, then Workers, then other buildings), nearest first.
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
                Consider(candidate.Id, candidate.Position, candidate.IsWorker ? 2 : 0, RobotEdgeDistance(candidate, robot.Position));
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
            if (priority > bestPriority || distance > range + RangeTolerance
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

    private bool IsRearmSatisfied(CombatState combat)
    {
        bool hasPendingAttack = !combat.ResumeTarget.IsNone && TryGetTarget(combat.ResumeTarget, out _);
        return hasPendingAttack ? combat.Ammo > 0 : combat.IsMagazineFull;
    }

    private bool BeginRearming(RobotState robot, CombatState combat, EntityId targetToResume)
    {
        combat.ResumeTarget = !targetToResume.IsNone && TryGetTarget(targetToResume, out _) ? targetToResume : EntityId.None;
        combat.Target = CombatTarget.None;
        if (!TrySelectAndMoveToMunitionsFactory(robot, combat))
        {
            StopAndWait(robot, combat, CombatStop.NoReachableMunitionsFactory);
            return false;
        }

        return true;
    }

    private bool TrySelectAndMoveToMunitionsFactory(RobotState robot, CombatState combat)
    {
        combat.RearmStation = EntityId.None;
        if (!TryFindNearestMunitionsFactory(robot, combat, out EntityId station, out bool inReach, out Vector3 point, out Vector3[]? path))
        {
            return false;
        }

        combat.RearmStation = station;
        combat.Order = CombatOrder.Rearming;
        combat.Stop = CombatStop.None;
        if (inReach)
        {
            robot.Mover.Stop(this);
            TryReload(robot, combat);
        }
        else
        {
            robot.Mover.TryMoveToValidated(this, point, path, CombatStoppingDistance);
        }

        return true;
    }

    /// <summary>The nearest finished Munitions Factory of the robot's Side that it stands at or can reach.</summary>
    private bool TryFindNearestMunitionsFactory(
        RobotState robot, CombatState combat, out EntityId station, out bool inReach, out Vector3 point, out Vector3[]? path)
    {
        station = EntityId.None;
        inReach = false;
        point = robot.Position;
        path = null;
        List<BuildingState> candidates = new();
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == robot.Side && building.IsOperational && IsMunitionsFactory(building))
            {
                candidates.Add(building);
            }
        }

        Vector3 from = robot.Position;
        candidates.Sort((a, b) =>
        {
            int byDistance = SimMath.DistanceSquared(from, a.Position).CompareTo(SimMath.DistanceSquared(from, b.Position));
            return byDistance != 0 ? byDistance : a.Id.CompareTo(b.Id);
        });

        foreach (BuildingState candidate in candidates)
        {
            if (DistanceToEdge(candidate, from) <= combat.RearmReach + RearmReachTolerance)
            {
                station = candidate.Id;
                inReach = true;
                return true;
            }

            if (TryFindInteractionPoint(robot, candidate.Position, candidate.Footprint, combat.RearmReach, out point, out path))
            {
                station = candidate.Id;
                return true;
            }
        }

        point = robot.Position;
        path = null;
        return false;
    }

    private void TryReload(RobotState robot, CombatState combat)
    {
        int needed = SimMath.Max(0, combat.MagazineCapacity - combat.Ammo);
        GoodsContext at = GoodsContext.At(robot.Position);
        int take = SimMath.Min(needed, Goods.Available(robot.Side, at).Ammo);
        if (take > 0 && Goods.TryCharge(robot.Side, at, new GoodAmounts(0, 0, 0, 0, take)))
        {
            combat.Ammo += take;
        }

        if (IsRearmSatisfied(combat))
        {
            ResumeAfterRearm(robot, combat);
        }
        else
        {
            combat.Order = CombatOrder.WaitingForAmmo;
            combat.Stop = CombatStop.WaitingForAmmo;
            robot.Mover.Stop(this);
        }
    }

    private void ResumeAfterRearm(RobotState robot, CombatState combat)
    {
        EntityId pending = combat.ResumeTarget;
        combat.RearmStation = EntityId.None;
        combat.ResumeTarget = EntityId.None;
        combat.Stop = CombatStop.None;
        if (!pending.IsNone && TryGetTarget(pending, out _)
            && Attack(robot, combat, pending, matchEnded: false) == CombatOrderRejection.None)
        {
            return;
        }

        combat.Order = CombatOrder.Idle;
        robot.Mover.Stop(this);
    }

    private void StopAndWait(RobotState robot, CombatState combat, CombatStop reason)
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
    private void HandleEmptyMagazine(RobotState robot, CombatState combat, EntityId targetToResume, bool resumeAttackMove)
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

    private void FireShot(RobotState robot, CombatState combat, EntityId target)
    {
        if (combat.Ammo <= 0 || !TryGetTarget(target, out TargetShape shape))
        {
            return;
        }

        combat.Ammo--;
        combat.ShotCooldown = combat.ShotInterval;
        ResolveShot(robot.Id, robot.Side, robot.Position, robot.Position + _robotMuzzle, target, shape.Center + _robotAim, combat.DamagePerShot);
    }
}
