using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Bot;

/// <summary>Manages the Bot's Reserve, attack wave launches, fallback timer, HQ recall, and target selection.</summary>
internal sealed partial class BotCombatDirector
{
    private readonly List<Robot> reserveRobots = new();
    private readonly List<Robot> attackGroup = new();
    private readonly List<Robot> visibleEnemyRobotsBuffer = new();
    private readonly List<Building> visibleEnemyBuildingsBuffer = new();
    private readonly List<Robot> readyAttackersBuffer = new();
    private readonly List<Robot> groupMoveBuffer = new();

    private float firstAttackLaunchSeconds = -1f;
    private int launchCount;
    private bool hasEverHadFullReserve;
    private bool fallbackTimerRunning;
    private float fallbackTimerElapsed;
    private bool hqRecallActive;
    private bool awaitingRegroup;
    private float hqThreatClearTimer;
    private float lastHqDamagedTime = -100f;

    public IReadOnlyList<Robot> ReserveRobots => reserveRobots;
    public IReadOnlyList<Robot> AttackGroup => attackGroup;
    public float FirstAttackLaunchSeconds => firstAttackLaunchSeconds;
    public int LaunchCount => launchCount;
    public bool FallbackTimerRunning => fallbackTimerRunning;
    public float FallbackTimerElapsed => fallbackTimerElapsed;
    public bool IsHqRecallActive => hqRecallActive;
    public bool IsAwaitingRegroup => awaitingRegroup;

    public void Reset()
    {
        reserveRobots.Clear();
        attackGroup.Clear();
        firstAttackLaunchSeconds = -1f;
        launchCount = 0;
        hasEverHadFullReserve = false;
        fallbackTimerRunning = false;
        fallbackTimerElapsed = 0f;
        hqRecallActive = false;
        awaitingRegroup = false;
        hqThreatClearTimer = 0f;
        lastHqDamagedTime = -100f;
    }

    public void AdvanceTimers(float deltaTime)
    {
        if (deltaTime > 0f && fallbackTimerRunning)
        {
            fallbackTimerElapsed += deltaTime;
        }
    }

    public void PruneDead()
    {
        BotQueries.PruneDeadRobots(reserveRobots);
        BotQueries.PruneDeadRobots(attackGroup);
    }

    public bool HasFullReserve(MatchConfig? config)
    {
        return CountFullyLoadedReserve() >= GetRequiredReserveCount(config);
    }

    public void OnHqDamaged(SideId controlledSide, MatchController controller, Building hq, float matchElapsedSeconds)
    {
        hqRecallActive = true;
        hqThreatClearTimer = 0f;
        lastHqDamagedTime = matchElapsedSeconds;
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
        if (!hasEverHadFullReserve && hasFullReserve)
        {
            hasEverHadFullReserve = true;
            fallbackTimerRunning = true;
            fallbackTimerElapsed = 0f;
        }

        SideEntity? hqThreat = FindHighestPriorityHqThreat(controlledSide, controller, ownHq, tuning.HqDefenseRadius);
        if (hqRecallActive)
        {
            if (hqThreat != null)
            {
                hqThreatClearTimer = 0f;
            }
            else if (deltaTime > 0f)
            {
                hqThreatClearTimer += deltaTime;
            }

            float grace = tuning.ThreatClearGraceSeconds;
            bool enoughTimeSinceDamage = (matchElapsedSeconds - lastHqDamagedTime) >= grace;
            if (hqThreat == null && hqThreatClearTimer >= grace && enoughTimeSinceDamage)
            {
                hqRecallActive = false;
                awaitingRegroup = true;
                hqThreatClearTimer = 0f;
            }
        }

        Vector3 hqRallyPoint = BotQueries.GetHqRallyPoint(controller, ownHq);
        DriveHomeCombatRobots(controller, side, hqThreat, hqRallyPoint, tuning.RallyArrivalTolerance);

        if (!hqRecallActive && hqThreat == null && hasFullReserve)
        {
            TryLaunchAttackGroup(side, config, tuning, hqRallyPoint, matchElapsedSeconds);
        }

        if (attackGroup.Count > 0)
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
        groupMoveBuffer.Clear();

        for (int i = 0; i < attackGroup.Count; i++)
        {
            Robot attacker = attackGroup[i];
            if (attacker == null || !GodotObject.IsInstanceValid(attacker) || !attacker.IsAlive)
            {
                continue;
            }

            if (!TryIssueRecallAttackOrder(attacker, hqThreat, controller))
            {
                groupMoveBuffer.Add(attacker);
            }
        }

        attackGroup.Clear();

        for (int i = 0; i < reserveRobots.Count; i++)
        {
            Robot defender = reserveRobots[i];
            if (defender == null || !GodotObject.IsInstanceValid(defender) || !defender.IsAlive)
            {
                continue;
            }

            if (!TryIssueRecallAttackOrder(defender, hqThreat, controller))
            {
                groupMoveBuffer.Add(defender);
            }
        }

        if (groupMoveBuffer.Count > 0)
        {
            RobotCommandService.IssueMoveOrder(groupMoveBuffer, rallyPoint, stoppingDistance: 1.5f);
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

            if (reserveRobots.Contains(r) || attackGroup.Contains(r))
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
        while (reserveRobots.Count < requiredReserve && candidateIndex < candidates.Count)
        {
            reserveRobots.Add(candidates[candidateIndex++]);
        }

        for (int i = 0; i < reserveRobots.Count && candidateIndex < candidates.Count; i++)
        {
            if (BotQueries.IsFullyLoaded(reserveRobots[i]))
            {
                continue;
            }

            Robot replacement = candidates[candidateIndex];
            if (!BotQueries.IsFullyLoaded(replacement))
            {
                break;
            }

            reserveRobots[i] = replacement;
            candidateIndex++;
        }
    }

    private void DriveHomeCombatRobots(MatchController controller, SideState side, SideEntity? hqThreat, Vector3 hqRallyPoint, float rallyArrivalTolerance)
    {
        bool hasMunitionsFactory = BotQueries.CountOperationalBuildings(side, BuildingType.MunitionsFactory) > 0;
        bool hasAmmoInStockpile = side.Stockpile.Ammo > 0;
        groupMoveBuffer.Clear();

        IReadOnlyList<Robot> robots = side.Robots;
        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive || robot.Type != RobotType.CombatRobot || robot.Combat == null)
            {
                continue;
            }

            if (attackGroup.Contains(robot))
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
                    groupMoveBuffer.Add(robot);
                }
            }
        }

        if (groupMoveBuffer.Count > 0)
        {
            RobotCommandService.IssueMoveOrder(groupMoveBuffer, hqRallyPoint, stoppingDistance: 1.5f);
        }
    }

    private bool TryLaunchAttackGroup(SideState side, MatchConfig config, BotTuningValues tuning, Vector3 hqRallyPoint, float matchElapsedSeconds)
    {
        float regroupRadiusSqr = tuning.RegroupRadius * tuning.RegroupRadius;
        if (awaitingRegroup)
        {
            for (int i = 0; i < reserveRobots.Count; i++)
            {
                Robot res = reserveRobots[i];
                if (res != null && GodotObject.IsInstanceValid(res) && res.IsAlive
                    && BotQueries.HorizontalSqrDistance(BotQueries.GetWorldPosition(res), hqRallyPoint) > regroupRadiusSqr)
                {
                    return false;
                }
            }
        }

        readyAttackersBuffer.Clear();
        IReadOnlyList<Robot> robots = side.Robots;
        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive || r.Type != RobotType.CombatRobot || r.Combat == null)
            {
                continue;
            }

            if (reserveRobots.Contains(r) || attackGroup.Contains(r))
            {
                continue;
            }

            if (BotQueries.IsRearming(r.Combat) || !BotQueries.IsFullyLoaded(r))
            {
                continue;
            }

            if (awaitingRegroup && BotQueries.HorizontalSqrDistance(BotQueries.GetWorldPosition(r), hqRallyPoint) > regroupRadiusSqr)
            {
                continue;
            }

            readyAttackersBuffer.Add(r);
        }

        int normalThreshold = Mathf.Max(1, config.BotAttackLaunchCount);
        int fallbackThreshold = Mathf.Max(1, config.BotFallbackLaunchCount);
        float fallbackWait = Mathf.Max(1f, config.BotFallbackWaitSeconds);

        bool normalReady = readyAttackersBuffer.Count >= normalThreshold;
        bool fallbackReady = fallbackTimerRunning
            && fallbackTimerElapsed >= fallbackWait
            && readyAttackersBuffer.Count >= fallbackThreshold;

        if (!normalReady && !fallbackReady)
        {
            return false;
        }

        for (int i = 0; i < readyAttackersBuffer.Count; i++)
        {
            attackGroup.Add(readyAttackersBuffer[i]);
        }

        awaitingRegroup = false;
        launchCount++;
        if (firstAttackLaunchSeconds < 0f)
        {
            firstAttackLaunchSeconds = matchElapsedSeconds;
        }

        fallbackTimerRunning = true;
        fallbackTimerElapsed = 0f;
        return true;
    }

    private SideEntity? SelectAttackGroupTarget(SideId controlledSide, MatchController controller, BotTuningValues tuning)
    {
        FogOfWarSystem? fog = controller.FogOfWar;
        Building? enemyHq = BotQueries.FindNearestEnemyHq(controller, controlledSide);
        Vector3 groupCentroid = ComputeActiveGroupCentroid();

        if (fog != null && fog.IsInitialized)
        {
            fog.GetVisibleEnemyRobots(controlledSide, visibleEnemyRobotsBuffer);
            fog.GetVisibleEnemyBuildings(controlledSide, visibleEnemyBuildingsBuffer);

            SideEntity? bestThreat = null;
            float bestThreatDistSqr = float.MaxValue;

            for (int i = 0; i < visibleEnemyRobotsBuffer.Count; i++)
            {
                Robot enemy = visibleEnemyRobotsBuffer[i];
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

            for (int i = 0; i < visibleEnemyBuildingsBuffer.Count; i++)
            {
                Building enemyBuilding = visibleEnemyBuildingsBuffer[i];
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

            for (int i = 0; i < visibleEnemyBuildingsBuffer.Count; i++)
            {
                Building enemyBuilding = visibleEnemyBuildingsBuffer[i];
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

        fog.GetVisibleEnemyRobots(controlledSide, visibleEnemyRobotsBuffer);
        fog.GetVisibleEnemyBuildings(controlledSide, visibleEnemyBuildingsBuffer);

        SideEntity? bestCombatThreat = null;
        float bestCombatDistSqr = float.MaxValue;
        SideEntity? bestOtherThreat = null;
        float bestOtherDistSqr = float.MaxValue;

        for (int i = 0; i < visibleEnemyRobotsBuffer.Count; i++)
        {
            Robot enemy = visibleEnemyRobotsBuffer[i];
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

        for (int i = 0; i < visibleEnemyBuildingsBuffer.Count; i++)
        {
            Building enemyBuilding = visibleEnemyBuildingsBuffer[i];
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
        for (int i = 0; i < attackGroup.Count; i++)
        {
            Robot r = attackGroup[i];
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

        for (int i = 0; i < attackGroup.Count; i++)
        {
            Robot r = attackGroup[i];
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
        for (int i = 0; i < attackGroup.Count; i++)
        {
            Robot r = attackGroup[i];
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
        for (int i = 0; i < reserveRobots.Count; i++)
        {
            if (BotQueries.IsFullyLoaded(reserveRobots[i]))
            {
                count++;
            }
        }
        return count;
    }
}
