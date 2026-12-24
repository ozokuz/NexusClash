using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Bot;

/// <summary>Manages the Bot's Reserve, attack wave launches, fallback timer, HQ recall, and target selection.</summary>
internal sealed partial class BotCombatDirector
{
    private readonly List<EntityId> _reserveRobots = new();
    private readonly List<EntityId> _attackGroup = new();
    private readonly List<RobotState> _visibleEnemyRobotsBuffer = new();
    private readonly List<BuildingState> _visibleEnemyBuildingsBuffer = new();
    private readonly List<EntityId> _readyAttackersBuffer = new();
    private readonly List<EntityId> _groupMoveBuffer = new();

    private bool _hasEverHadFullReserve;
    private float _hqThreatClearTimer;
    private float _lastHqDamagedTime = -100f;

    public IReadOnlyList<EntityId> ReserveRobots => _reserveRobots;
    public IReadOnlyList<EntityId> AttackGroup => _attackGroup;
    public float FirstAttackLaunchSeconds { get; private set; } = -1f;
    public int LaunchCount { get; private set; }
    public bool FallbackTimerRunning { get; private set; }
    public float FallbackTimerElapsed { get; private set; }
    public bool IsHqRecallActive { get; private set; }
    public bool IsAwaitingRegroup { get; private set; }

    public void Reset()
    {
        _reserveRobots.Clear();
        _attackGroup.Clear();
        FirstAttackLaunchSeconds = -1f;
        LaunchCount = 0;
        _hasEverHadFullReserve = false;
        FallbackTimerRunning = false;
        FallbackTimerElapsed = 0f;
        IsHqRecallActive = false;
        IsAwaitingRegroup = false;
        _hqThreatClearTimer = 0f;
        _lastHqDamagedTime = -100f;
    }

    public void AdvanceTimers(float deltaTime)
    {
        if (deltaTime > 0f && FallbackTimerRunning)
        {
            FallbackTimerElapsed += deltaTime;
        }
    }

    public void PruneDead(BotWorld w)
    {
        w.PruneDeadRobots(_reserveRobots);
        w.PruneDeadRobots(_attackGroup);
    }

    public bool HasFullReserve(BotWorld w) => CountFullyLoadedReserve(w) >= RequiredReserveCount(w.Tuning);

    public void OnHqDamaged(BotWorld w, BuildingState hq, float matchElapsedSeconds)
    {
        IsHqRecallActive = true;
        _hqThreatClearTimer = 0f;
        _lastHqDamagedTime = matchElapsedSeconds;
        TriggerHqRecall(w, hq);
    }

    public void TickCombatAndDefense(BotWorld w, float deltaTime, float matchElapsedSeconds)
    {
        BotTuningRecord tuning = w.Tuning;
        BuildingState ownHq = w.Hq!;
        int requiredReserve = RequiredReserveCount(tuning);

        AssignReserveSlots(w, requiredReserve);

        bool hasFullReserve = CountFullyLoadedReserve(w) >= requiredReserve;
        if (!_hasEverHadFullReserve && hasFullReserve)
        {
            _hasEverHadFullReserve = true;
            FallbackTimerRunning = true;
            FallbackTimerElapsed = 0f;
        }

        EntityId hqThreat = FindHighestPriorityHqThreat(w, ownHq, tuning.HqDefenseRadius);
        if (IsHqRecallActive)
        {
            if (!hqThreat.IsNone)
            {
                _hqThreatClearTimer = 0f;
            }
            else if (deltaTime > 0f)
            {
                _hqThreatClearTimer += deltaTime;
            }

            float grace = tuning.ThreatClearGraceSeconds;
            bool enoughTimeSinceDamage = (matchElapsedSeconds - _lastHqDamagedTime) >= grace;
            if (hqThreat.IsNone && _hqThreatClearTimer >= grace && enoughTimeSinceDamage)
            {
                IsHqRecallActive = false;
                IsAwaitingRegroup = true;
                _hqThreatClearTimer = 0f;
            }
        }

        Vector3 hqRallyPoint = w.GetHqRallyPoint(ownHq);
        DriveHomeCombatRobots(w, hqThreat, hqRallyPoint, tuning.RallyArrivalTolerance);

        if (!IsHqRecallActive && hqThreat.IsNone && hasFullReserve)
        {
            TryLaunchAttackGroup(w, hqRallyPoint, matchElapsedSeconds);
        }

        if (_attackGroup.Count > 0)
        {
            DriveAttackGroup(w);
        }
    }

    private void TriggerHqRecall(BotWorld w, BuildingState ownHq)
    {
        PruneDead(w);
        EntityId hqThreat = FindHighestPriorityHqThreat(w, ownHq, w.Tuning.HqDefenseRadius);
        Vector3 rallyPoint = w.GetHqRallyPoint(ownHq);
        _groupMoveBuffer.Clear();

        foreach (EntityId attacker in _attackGroup)
        {
            if (w.IsLive(attacker) && !TryIssueRecallAttackOrder(w, attacker, hqThreat))
            {
                _groupMoveBuffer.Add(attacker);
            }
        }

        _attackGroup.Clear();

        foreach (EntityId defender in _reserveRobots)
        {
            if (w.IsLive(defender) && !TryIssueRecallAttackOrder(w, defender, hqThreat))
            {
                _groupMoveBuffer.Add(defender);
            }
        }

        if (_groupMoveBuffer.Count > 0)
        {
            w.Move(_groupMoveBuffer, rallyPoint, 1.5f);
        }
    }

    private static bool TryIssueRecallAttackOrder(BotWorld w, EntityId robot, EntityId threat)
    {
        if (threat.IsNone || w.Robot(robot) is not { IsAlive: true, Weapon: WeaponState combat } || !combat.IsLoaded)
        {
            return false;
        }

        return w.ForRobot(MatchOrderKind.Attack, robot, threat).Applied;
    }

    private void AssignReserveSlots(BotWorld w, int requiredReserve)
    {
        if (requiredReserve <= 0)
        {
            return;
        }

        List<RobotState> candidates = new();
        foreach (RobotState r in w.Robots)
        {
            if (r.IsAlive && r.Definition == BotDefinitions.CombatRobot && !_reserveRobots.Contains(r.Id) && !_attackGroup.Contains(r.Id))
            {
                candidates.Add(r);
            }
        }

        // A stable sort: equal candidates keep entity-id order.
        List<RobotState> sorted = new(candidates.Count);
        foreach (RobotState candidate in candidates.OrderByDescending(r => w.IsFullyLoaded(r.Id) ? 1 : 0).ThenByDescending(r => r.Weapon?.Ammo ?? 0))
        {
            sorted.Add(candidate);
        }

        int candidateIndex = 0;
        while (_reserveRobots.Count < requiredReserve && candidateIndex < sorted.Count)
        {
            _reserveRobots.Add(sorted[candidateIndex++].Id);
        }

        for (int i = 0; i < _reserveRobots.Count && candidateIndex < sorted.Count; i++)
        {
            if (w.IsFullyLoaded(_reserveRobots[i]))
            {
                continue;
            }

            RobotState replacement = sorted[candidateIndex];
            if (!w.IsFullyLoaded(replacement.Id))
            {
                break;
            }

            _reserveRobots[i] = replacement.Id;
            candidateIndex++;
        }
    }

    private void DriveHomeCombatRobots(BotWorld w, EntityId hqThreat, Vector3 hqRallyPoint, float rallyArrivalTolerance)
    {
        bool hasMunitionsFactory = w.CountOperationalBuildings(BotDefinitions.MunitionsFactory) > 0;
        bool hasAmmoInStockpile = w.InStockpile(BotDefinitions.Ammo) > 0;
        _groupMoveBuffer.Clear();

        foreach (RobotState robot in w.Robots)
        {
            if (!robot.IsAlive || robot.Definition != BotDefinitions.CombatRobot || robot.Weapon is not WeaponState combat)
            {
                continue;
            }

            if (_attackGroup.Contains(robot.Id) || BotWorld.IsRearming(combat))
            {
                continue;
            }

            if (!hqThreat.IsNone && combat.IsLoaded)
            {
                if (!BotWorld.IsAttacking(combat, hqThreat))
                {
                    w.ForRobot(MatchOrderKind.Attack, robot.Id, hqThreat);
                }

                continue;
            }

            if (!w.IsFullyLoaded(robot.Id) && hasMunitionsFactory)
            {
                if (!combat.IsLoaded || hasAmmoInStockpile)
                {
                    w.ForRobot(MatchOrderKind.Rearm, robot.Id, EntityId.None);
                }

                continue;
            }

            if (combat.Order == CombatOrder.Idle
                && BotWorld.HorizontalSqrDistance(robot.Position, hqRallyPoint) > rallyArrivalTolerance * rallyArrivalTolerance)
            {
                _groupMoveBuffer.Add(robot.Id);
            }
        }

        if (_groupMoveBuffer.Count > 0)
        {
            w.Move(_groupMoveBuffer, hqRallyPoint, 1.5f);
        }
    }

    private bool TryLaunchAttackGroup(BotWorld w, Vector3 hqRallyPoint, float matchElapsedSeconds)
    {
        BotTuningRecord tuning = w.Tuning;
        float regroupRadiusSqr = tuning.RegroupRadius * tuning.RegroupRadius;
        if (IsAwaitingRegroup)
        {
            foreach (EntityId id in _reserveRobots)
            {
                if (w.Robot(id) is { IsAlive: true } res && BotWorld.HorizontalSqrDistance(res.Position, hqRallyPoint) > regroupRadiusSqr)
                {
                    return false;
                }
            }
        }

        _readyAttackersBuffer.Clear();
        foreach (RobotState r in w.Robots)
        {
            if (!r.IsAlive || r.Definition != BotDefinitions.CombatRobot || r.Weapon is not WeaponState combat)
            {
                continue;
            }

            if (_reserveRobots.Contains(r.Id) || _attackGroup.Contains(r.Id) || BotWorld.IsRearming(combat) || !w.IsFullyLoaded(r.Id))
            {
                continue;
            }

            if (IsAwaitingRegroup && BotWorld.HorizontalSqrDistance(r.Position, hqRallyPoint) > regroupRadiusSqr)
            {
                continue;
            }

            _readyAttackersBuffer.Add(r.Id);
        }

        int normalThreshold = SimMath.Max(1, tuning.AttackLaunchCount);
        int fallbackThreshold = SimMath.Max(1, tuning.FallbackLaunchCount);
        float fallbackWait = SimMath.Max(1f, tuning.FallbackWaitSeconds);

        bool normalReady = _readyAttackersBuffer.Count >= normalThreshold;
        bool fallbackReady = FallbackTimerRunning
            && FallbackTimerElapsed >= fallbackWait
            && _readyAttackersBuffer.Count >= fallbackThreshold;

        if (!normalReady && !fallbackReady)
        {
            return false;
        }

        _attackGroup.AddRange(_readyAttackersBuffer);
        IsAwaitingRegroup = false;
        LaunchCount++;
        if (FirstAttackLaunchSeconds < 0f)
        {
            FirstAttackLaunchSeconds = matchElapsedSeconds;
        }

        FallbackTimerRunning = true;
        FallbackTimerElapsed = 0f;
        return true;
    }

    private EntityId FindHighestPriorityHqThreat(BotWorld w, BuildingState ownHq, float hqDefenseRadius)
    {
        Vector3 hqPos = ownHq.Position;
        float maxDistSqr = hqDefenseRadius * hqDefenseRadius;

        w.GetVisibleEnemyRobots(_visibleEnemyRobotsBuffer);
        w.GetVisibleEnemyBuildings(_visibleEnemyBuildingsBuffer);

        EntityId bestCombatThreat = EntityId.None;
        float bestCombatDistSqr = float.MaxValue;
        EntityId bestOtherThreat = EntityId.None;
        float bestOtherDistSqr = float.MaxValue;

        foreach (RobotState enemy in _visibleEnemyRobotsBuffer)
        {
            float distSqr = BotWorld.HorizontalSqrDistance(enemy.Position, hqPos);
            if (distSqr > maxDistSqr)
            {
                continue;
            }

            if (enemy.Definition == BotDefinitions.CombatRobot)
            {
                if (distSqr < bestCombatDistSqr)
                {
                    bestCombatDistSqr = distSqr;
                    bestCombatThreat = enemy.Id;
                }
            }
            else if (distSqr < bestOtherDistSqr)
            {
                bestOtherDistSqr = distSqr;
                bestOtherThreat = enemy.Id;
            }
        }

        foreach (BuildingState enemyBuilding in _visibleEnemyBuildingsBuffer)
        {
            if (enemyBuilding.Definition != BotDefinitions.Turret)
            {
                continue;
            }

            float distSqr = BotWorld.HorizontalSqrDistance(enemyBuilding.Position, hqPos);
            if (distSqr <= maxDistSqr && distSqr < bestCombatDistSqr)
            {
                bestCombatDistSqr = distSqr;
                bestCombatThreat = enemyBuilding.Id;
            }
        }

        return bestCombatThreat.IsNone ? bestOtherThreat : bestCombatThreat;
    }

    private static int RequiredReserveCount(BotTuningRecord tuning) => SimMath.Max(0, tuning.ReserveCount);

    private int CountFullyLoadedReserve(BotWorld w)
    {
        int count = 0;
        foreach (EntityId id in _reserveRobots)
        {
            if (w.IsFullyLoaded(id))
            {
                count++;
            }
        }

        return count;
    }
}
