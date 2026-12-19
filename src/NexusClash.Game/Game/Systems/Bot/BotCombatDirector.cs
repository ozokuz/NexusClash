using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Bot;

/// <summary>Manages the Bot's Reserve, attack wave launches, fallback timer, HQ recall, and target selection.</summary>
internal sealed partial class BotCombatDirector
{
    private readonly List<Robot> _reserveRobots = new();
    private readonly List<Robot> _attackGroup = new();
    private readonly List<Robot> _visibleEnemyRobotsBuffer = new();
    private readonly List<Building> _visibleEnemyBuildingsBuffer = new();
    private readonly List<Robot> _readyAttackersBuffer = new();
    private readonly List<Robot> _groupMoveBuffer = new();

    private float _firstAttackLaunchSeconds = -1f;
    private int _launchCount;
    private bool _hasEverHadFullReserve;
    private bool _fallbackTimerRunning;
    private float _fallbackTimerElapsed;
    private bool _hqRecallActive;
    private bool _awaitingRegroup;
    private float _hqThreatClearTimer;
    private float _lastHqDamagedTime = -100f;

    public IReadOnlyList<Robot> ReserveRobots => _reserveRobots;
    public IReadOnlyList<Robot> AttackGroup => _attackGroup;
    public float FirstAttackLaunchSeconds => _firstAttackLaunchSeconds;
    public int LaunchCount => _launchCount;
    public bool FallbackTimerRunning => _fallbackTimerRunning;
    public float FallbackTimerElapsed => _fallbackTimerElapsed;
    public bool IsHqRecallActive => _hqRecallActive;
    public bool IsAwaitingRegroup => _awaitingRegroup;

    public void Reset()
    {
        _reserveRobots.Clear();
        _attackGroup.Clear();
        _firstAttackLaunchSeconds = -1f;
        _launchCount = 0;
        _hasEverHadFullReserve = false;
        _fallbackTimerRunning = false;
        _fallbackTimerElapsed = 0f;
        _hqRecallActive = false;
        _awaitingRegroup = false;
        _hqThreatClearTimer = 0f;
        _lastHqDamagedTime = -100f;
    }

    public void AdvanceTimers(float deltaTime)
    {
        if (deltaTime > 0f && _fallbackTimerRunning)
        {
            _fallbackTimerElapsed += deltaTime;
        }
    }

    public void PruneDead()
    {
        BotQueries.PruneDeadRobots(_reserveRobots);
        BotQueries.PruneDeadRobots(_attackGroup);
    }

    public bool HasFullReserve(MatchConfig? config)
    {
        return CountFullyLoadedReserve() >= GetRequiredReserveCount(config);
    }

    public void OnHqDamaged(SideId controlledSide, MatchController controller, Building hq, float matchElapsedSeconds)
    {
        _hqRecallActive = true;
        _hqThreatClearTimer = 0f;
        _lastHqDamagedTime = matchElapsedSeconds;
        TriggerHqRecall(controlledSide, controller, hq);
    }

    public void TickCombatAndDefense(SideId controlledSide, MatchController controller, SideState side, float deltaTime, float matchElapsedSeconds)
    {
        MatchConfig config = controller.Config!;
        BotTuningValues tuning = BotQueries.ResolveTuning(config);
        Building ownHq = side.HQ!;
        int requiredReserve = GetRequiredReserveCount(config);

        AssignReserveSlots(side, requiredReserve);

        bool hasFullReserve = CountFullyLoadedReserve() >= requiredReserve;
        if (!_hasEverHadFullReserve && hasFullReserve)
        {
            _hasEverHadFullReserve = true;
            _fallbackTimerRunning = true;
            _fallbackTimerElapsed = 0f;
        }

        SideEntity? hqThreat = FindHighestPriorityHqThreat(controlledSide, controller, ownHq, tuning.HqDefenseRadius);
        if (_hqRecallActive)
        {
            if (hqThreat != null)
            {
                _hqThreatClearTimer = 0f;
            }
            else if (deltaTime > 0f)
            {
                _hqThreatClearTimer += deltaTime;
            }

            float grace = tuning.ThreatClearGraceSeconds;
            bool enoughTimeSinceDamage = (matchElapsedSeconds - _lastHqDamagedTime) >= grace;
            if (hqThreat == null && _hqThreatClearTimer >= grace && enoughTimeSinceDamage)
            {
                _hqRecallActive = false;
                _awaitingRegroup = true;
                _hqThreatClearTimer = 0f;
            }
        }

        Vector3 hqRallyPoint = BotQueries.GetHqRallyPoint(controller, ownHq);
        DriveHomeCombatRobots(controller, side, hqThreat, hqRallyPoint, tuning.RallyArrivalTolerance);

        if (!_hqRecallActive && hqThreat == null && hasFullReserve)
        {
            TryLaunchAttackGroup(side, config, tuning, hqRallyPoint, matchElapsedSeconds);
        }

        if (_attackGroup.Count > 0)
        {
            DriveAttackGroup(controlledSide, controller, tuning);
        }
    }

    private void TriggerHqRecall(SideId controlledSide, MatchController controller, Building ownHq)
    {
        PruneDead();
        BotTuningValues tuning = BotQueries.ResolveTuning(controller.Config);
        SideEntity? hqThreat = FindHighestPriorityHqThreat(controlledSide, controller, ownHq, tuning.HqDefenseRadius);
        Vector3 rallyPoint = BotQueries.GetHqRallyPoint(controller, ownHq);
        _groupMoveBuffer.Clear();

        for (int i = 0; i < _attackGroup.Count; i++)
        {
            Robot attacker = _attackGroup[i];
            if (attacker == null || !GodotObject.IsInstanceValid(attacker) || !attacker.IsAlive)
            {
                continue;
            }

            if (!TryIssueRecallAttackOrder(attacker, hqThreat, controller))
            {
                _groupMoveBuffer.Add(attacker);
            }
        }

        _attackGroup.Clear();

        for (int i = 0; i < _reserveRobots.Count; i++)
        {
            Robot defender = _reserveRobots[i];
            if (defender == null || !GodotObject.IsInstanceValid(defender) || !defender.IsAlive)
            {
                continue;
            }

            if (!TryIssueRecallAttackOrder(defender, hqThreat, controller))
            {
                _groupMoveBuffer.Add(defender);
            }
        }

        if (_groupMoveBuffer.Count > 0)
        {
            RobotCommandService.IssueMoveOrder(_groupMoveBuffer, rallyPoint, stoppingDistance: 1.5f);
        }
    }

    private static bool TryIssueRecallAttackOrder(Robot robot, SideEntity? threat, MatchController controller)
    {
        if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive || robot.Combat == null || threat == null || robot.CurrentAmmo <= 0)
        {
            return false;
        }

        return RobotCommandService.IssueAttackOrder(robot, threat, controller).AnyAccepted;
    }

    private void AssignReserveSlots(SideState side, int requiredReserve)
    {
        if (requiredReserve <= 0)
        {
            return;
        }

        List<Robot> candidates = new();
        IReadOnlyList<Robot> robots = side.Robots;
        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive || r.Type != RobotType.CombatRobot)
            {
                continue;
            }

            if (_reserveRobots.Contains(r) || _attackGroup.Contains(r))
            {
                continue;
            }

            candidates.Add(r);
        }

        candidates.Sort((a, b) =>
        {
            bool aFull = BotQueries.IsFullyLoaded(a);
            bool bFull = BotQueries.IsFullyLoaded(b);
            return aFull != bFull ? bFull.CompareTo(aFull) : b.CurrentAmmo.CompareTo(a.CurrentAmmo);
        });

        int candidateIndex = 0;
        while (_reserveRobots.Count < requiredReserve && candidateIndex < candidates.Count)
        {
            _reserveRobots.Add(candidates[candidateIndex++]);
        }

        for (int i = 0; i < _reserveRobots.Count && candidateIndex < candidates.Count; i++)
        {
            if (BotQueries.IsFullyLoaded(_reserveRobots[i]))
            {
                continue;
            }

            Robot replacement = candidates[candidateIndex];
            if (!BotQueries.IsFullyLoaded(replacement))
            {
                break;
            }

            _reserveRobots[i] = replacement;
            candidateIndex++;
        }
    }

    private void DriveHomeCombatRobots(MatchController controller, SideState side, SideEntity? hqThreat, Vector3 hqRallyPoint, float rallyArrivalTolerance)
    {
        bool hasMunitionsFactory = BotQueries.CountOperationalBuildings(side, BuildingType.MunitionsFactory) > 0;
        bool hasAmmoInStockpile = controller.GoodsOf(side.Side).Ammo > 0;
        _groupMoveBuffer.Clear();

        IReadOnlyList<Robot> robots = side.Robots;
        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive || robot.Type != RobotType.CombatRobot || robot.Combat == null)
            {
                continue;
            }

            if (_attackGroup.Contains(robot))
            {
                continue;
            }

            CombatRobotLogic combat = robot.Combat;
            if (BotQueries.IsRearming(combat))
            {
                continue;
            }

            if (hqThreat != null && robot.CurrentAmmo > 0)
            {
                if (combat.State != CombatRobotState.Attacking || combat.ExplicitTarget != hqThreat)
                {
                    RobotCommandService.IssueAttackOrder(robot, hqThreat, controller);
                }
                continue;
            }

            if (!BotQueries.IsFullyLoaded(robot))
            {
                if (hasMunitionsFactory)
                {
                    if (robot.CurrentAmmo == 0 || hasAmmoInStockpile)
                    {
                        RobotCommandService.IssueRearmOrder(robot, null, controller);
                    }
                    continue;
                }
            }

            if (combat.State == CombatRobotState.Idle)
            {
                Vector3 delta = BotQueries.GetWorldPosition(robot) - hqRallyPoint;
                delta.Y = 0f;
                if (delta.LengthSquared() > rallyArrivalTolerance * rallyArrivalTolerance)
                {
                    _groupMoveBuffer.Add(robot);
                }
            }
        }

        if (_groupMoveBuffer.Count > 0)
        {
            RobotCommandService.IssueMoveOrder(_groupMoveBuffer, hqRallyPoint, stoppingDistance: 1.5f);
        }
    }

    private bool TryLaunchAttackGroup(SideState side, MatchConfig config, BotTuningValues tuning, Vector3 hqRallyPoint, float matchElapsedSeconds)
    {
        float regroupRadiusSqr = tuning.RegroupRadius * tuning.RegroupRadius;
        if (_awaitingRegroup)
        {
            for (int i = 0; i < _reserveRobots.Count; i++)
            {
                Robot res = _reserveRobots[i];
                if (res != null && GodotObject.IsInstanceValid(res) && res.IsAlive
                    && BotQueries.HorizontalSqrDistance(BotQueries.GetWorldPosition(res), hqRallyPoint) > regroupRadiusSqr)
                {
                    return false;
                }
            }
        }

        _readyAttackersBuffer.Clear();
        IReadOnlyList<Robot> robots = side.Robots;
        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive || r.Type != RobotType.CombatRobot || r.Combat == null)
            {
                continue;
            }

            if (_reserveRobots.Contains(r) || _attackGroup.Contains(r))
            {
                continue;
            }

            if (BotQueries.IsRearming(r.Combat) || !BotQueries.IsFullyLoaded(r))
            {
                continue;
            }

            if (_awaitingRegroup && BotQueries.HorizontalSqrDistance(BotQueries.GetWorldPosition(r), hqRallyPoint) > regroupRadiusSqr)
            {
                continue;
            }

            _readyAttackersBuffer.Add(r);
        }

        int normalThreshold = Mathf.Max(1, config.BotAttackLaunchCount);
        int fallbackThreshold = Mathf.Max(1, config.BotFallbackLaunchCount);
        float fallbackWait = Mathf.Max(1f, config.BotFallbackWaitSeconds);

        bool normalReady = _readyAttackersBuffer.Count >= normalThreshold;
        bool fallbackReady = _fallbackTimerRunning
            && _fallbackTimerElapsed >= fallbackWait
            && _readyAttackersBuffer.Count >= fallbackThreshold;

        if (!normalReady && !fallbackReady)
        {
            return false;
        }

        for (int i = 0; i < _readyAttackersBuffer.Count; i++)
        {
            _attackGroup.Add(_readyAttackersBuffer[i]);
        }

        _awaitingRegroup = false;
        _launchCount++;
        if (_firstAttackLaunchSeconds < 0f)
        {
            _firstAttackLaunchSeconds = matchElapsedSeconds;
        }

        _fallbackTimerRunning = true;
        _fallbackTimerElapsed = 0f;
        return true;
    }

    private SideEntity? SelectAttackGroupTarget(SideId controlledSide, MatchController controller, BotTuningValues tuning)
    {
        FogOfWarSystem? fog = controller.FogOfWar;
        Building? enemyHq = BotQueries.FindNearestEnemyHq(controller, controlledSide);
        Vector3 groupCentroid = ComputeActiveGroupCentroid();

        if (fog != null && fog.IsInitialized)
        {
            fog.GetVisibleEnemyRobots(controlledSide, _visibleEnemyRobotsBuffer);
            fog.GetVisibleEnemyBuildings(controlledSide, _visibleEnemyBuildingsBuffer);

            SideEntity? bestThreat = null;
            float bestThreatDistSqr = float.MaxValue;

            for (int i = 0; i < _visibleEnemyRobotsBuffer.Count; i++)
            {
                Robot enemy = _visibleEnemyRobotsBuffer[i];
                if (enemy == null || !GodotObject.IsInstanceValid(enemy) || !enemy.IsAlive || enemy.Type != RobotType.CombatRobot)
                {
                    continue;
                }

                Vector3 enemyPos = BotQueries.GetWorldPosition(enemy);
                if (!IsNearAnyAttacker(enemyPos, tuning.LocalThreatRadius))
                {
                    continue;
                }

                float distSqr = BotQueries.HorizontalSqrDistance(enemyPos, groupCentroid);
                if (distSqr < bestThreatDistSqr)
                {
                    bestThreatDistSqr = distSqr;
                    bestThreat = enemy;
                }
            }

            for (int i = 0; i < _visibleEnemyBuildingsBuffer.Count; i++)
            {
                Building enemyBuilding = _visibleEnemyBuildingsBuffer[i];
                if (enemyBuilding == null || !GodotObject.IsInstanceValid(enemyBuilding) || !enemyBuilding.IsAlive || enemyBuilding.Type != BuildingType.Turret)
                {
                    continue;
                }

                Vector3 buildingPos = BotQueries.GetWorldPosition(enemyBuilding);
                if (!IsNearAnyAttacker(buildingPos, tuning.LocalThreatRadius))
                {
                    continue;
                }

                float distSqr = BotQueries.HorizontalSqrDistance(buildingPos, groupCentroid);
                if (distSqr < bestThreatDistSqr)
                {
                    bestThreatDistSqr = distSqr;
                    bestThreat = enemyBuilding;
                }
            }

            if (bestThreat != null)
            {
                return bestThreat;
            }

            if (enemyHq != null
                && GodotObject.IsInstanceValid(enemyHq)
                && enemyHq.IsAlive
                && IsNearAnyAttacker(BotQueries.GetWorldPosition(enemyHq), tuning.RouteTargetRadius)
                && fog.CanSideTargetEntity(controlledSide, enemyHq))
            {
                return enemyHq;
            }

            Building? bestInfra = null;
            float bestInfraDistSqr = float.MaxValue;

            for (int i = 0; i < _visibleEnemyBuildingsBuffer.Count; i++)
            {
                Building enemyBuilding = _visibleEnemyBuildingsBuffer[i];
                if (enemyBuilding == null || !GodotObject.IsInstanceValid(enemyBuilding) || !enemyBuilding.IsOperational)
                {
                    continue;
                }

                if (!enemyBuilding.IsResourceStation && !enemyBuilding.IsFactory)
                {
                    continue;
                }

                Vector3 buildingPos = BotQueries.GetWorldPosition(enemyBuilding);
                if (!IsNearAnyAttacker(buildingPos, tuning.RouteTargetRadius))
                {
                    continue;
                }

                float distSqr = BotQueries.HorizontalSqrDistance(buildingPos, groupCentroid);
                if (distSqr < bestInfraDistSqr)
                {
                    bestInfraDistSqr = distSqr;
                    bestInfra = enemyBuilding;
                }
            }

            if (bestInfra != null)
            {
                return bestInfra;
            }
        }

        return enemyHq != null && GodotObject.IsInstanceValid(enemyHq) && enemyHq.IsAlive ? enemyHq : null;
    }

    private SideEntity? FindHighestPriorityHqThreat(SideId controlledSide, MatchController controller, Building? ownHq, float hqDefenseRadius)
    {
        if (controller == null || ownHq == null || !GodotObject.IsInstanceValid(ownHq) || controller.FogOfWar == null || !controller.FogOfWar.IsInitialized)
        {
            return null;
        }

        FogOfWarSystem fog = controller.FogOfWar;
        Vector3 hqPos = BotQueries.GetWorldPosition(ownHq);
        float maxDistSqr = hqDefenseRadius * hqDefenseRadius;

        fog.GetVisibleEnemyRobots(controlledSide, _visibleEnemyRobotsBuffer);
        fog.GetVisibleEnemyBuildings(controlledSide, _visibleEnemyBuildingsBuffer);

        SideEntity? bestCombatThreat = null;
        float bestCombatDistSqr = float.MaxValue;
        SideEntity? bestOtherThreat = null;
        float bestOtherDistSqr = float.MaxValue;

        for (int i = 0; i < _visibleEnemyRobotsBuffer.Count; i++)
        {
            Robot enemy = _visibleEnemyRobotsBuffer[i];
            if (enemy == null || !GodotObject.IsInstanceValid(enemy) || !enemy.IsAlive)
            {
                continue;
            }

            float distSqr = BotQueries.HorizontalSqrDistance(BotQueries.GetWorldPosition(enemy), hqPos);
            if (distSqr > maxDistSqr)
            {
                continue;
            }

            if (enemy.Type == RobotType.CombatRobot)
            {
                if (distSqr < bestCombatDistSqr) { bestCombatDistSqr = distSqr; bestCombatThreat = enemy; }
            }
            else if (distSqr < bestOtherDistSqr)
            {
                bestOtherDistSqr = distSqr;
                bestOtherThreat = enemy;
            }
        }

        for (int i = 0; i < _visibleEnemyBuildingsBuffer.Count; i++)
        {
            Building enemyBuilding = _visibleEnemyBuildingsBuffer[i];
            if (enemyBuilding == null || !GodotObject.IsInstanceValid(enemyBuilding) || !enemyBuilding.IsAlive || enemyBuilding.Type != BuildingType.Turret)
            {
                continue;
            }

            float distSqr = BotQueries.HorizontalSqrDistance(BotQueries.GetWorldPosition(enemyBuilding), hqPos);
            if (distSqr <= maxDistSqr && distSqr < bestCombatDistSqr)
            {
                bestCombatDistSqr = distSqr;
                bestCombatThreat = enemyBuilding;
            }
        }

        return bestCombatThreat ?? bestOtherThreat;
    }

    private Vector3 ComputeActiveGroupCentroid()
    {
        Vector3 sum = Vector3.Zero;
        int count = 0;
        for (int i = 0; i < _attackGroup.Count; i++)
        {
            Robot r = _attackGroup[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive || (r.Combat != null && BotQueries.IsRearming(r.Combat)))
            {
                continue;
            }

            sum += BotQueries.GetWorldPosition(r);
            count++;
        }

        if (count > 0)
        {
            return sum / count;
        }

        for (int i = 0; i < _attackGroup.Count; i++)
        {
            Robot r = _attackGroup[i];
            if (r != null && GodotObject.IsInstanceValid(r) && r.IsAlive)
            {
                return BotQueries.GetWorldPosition(r);
            }
        }

        return Vector3.Zero;
    }

    private bool IsNearAnyAttacker(Vector3 worldPos, float radius)
    {
        float radiusSqr = radius * radius;
        for (int i = 0; i < _attackGroup.Count; i++)
        {
            Robot r = _attackGroup[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive || (r.Combat != null && BotQueries.IsRearming(r.Combat)))
            {
                continue;
            }

            if (BotQueries.HorizontalSqrDistance(BotQueries.GetWorldPosition(r), worldPos) <= radiusSqr)
            {
                return true;
            }
        }

        return false;
    }

    private static int GetRequiredReserveCount(MatchConfig? config)
    {
        return Mathf.Max(0, BotQueries.ResolveTuning(config).ReserveCount);
    }

    private int CountFullyLoadedReserve()
    {
        int count = 0;
        for (int i = 0; i < _reserveRobots.Count; i++)
        {
            if (BotQueries.IsFullyLoaded(_reserveRobots[i]))
            {
                count++;
            }
        }
        return count;
    }
}
