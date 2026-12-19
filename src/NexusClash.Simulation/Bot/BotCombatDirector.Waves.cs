using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Drives a launched attack wave with Attack-move Orders, as a player would: the wave heads for its
/// target and fights what it meets on the way. Its robots have Auto-rearm on, so an empty Magazine
/// sends one to Rearm and back into the Attack-move by itself.
/// </summary>
internal sealed partial class BotCombatDirector
{
    private readonly List<EntityId> _emptyMagazineBuffer = new();

    private void DriveAttackGroup(BotWorld w)
    {
        BotTuningRecord tuning = w.Tuning;
        if (SelectAttackGroupTarget(w) is not (EntityId target, Vector3 destination))
        {
            return;
        }

        float retargetSqr = tuning.WaveRetargetDistance * tuning.WaveRetargetDistance;
        bool canRearm = w.CountOperationalBuildings(BotDefinitions.MunitionsFactory) > 0;
        _groupMoveBuffer.Clear();
        _emptyMagazineBuffer.Clear();
        foreach (EntityId id in _attackGroup)
        {
            if (w.Robot(id) is not { IsAlive: true, Combat: CombatState combat } attacker)
            {
                continue;
            }

            if (BotWorld.IsRearming(combat) || BotWorld.IsAttacking(combat, target))
            {
                continue;
            }

            // It ran empty with no Munitions Factory to go to and stopped: Rearm it by Order once one stands.
            if (combat.Ammo <= 0)
            {
                if (canRearm && combat.Order == CombatOrder.Idle)
                {
                    _emptyMagazineBuffer.Add(id);
                }

                continue;
            }

            bool nearDestination = BotWorld.HorizontalSqrDistance(attacker.Position, destination) <= retargetSqr;
            if (combat.Order == CombatOrder.Idle && nearDestination)
            {
                // Arrived without meeting the target in weapon range: attack it outright.
                w.ForRobot(MatchOrderKind.Attack, id, target);
                continue;
            }

            if (combat.Order == CombatOrder.AttackMoving && BotWorld.HorizontalSqrDistance(combat.AttackMovePoint, destination) <= retargetSqr)
            {
                continue;
            }

            _groupMoveBuffer.Add(id);
        }

        if (_emptyMagazineBuffer.Count > 0)
        {
            w.ForRobots(MatchOrderKind.Rearm, _emptyMagazineBuffer, EntityId.None);
        }

        if (_groupMoveBuffer.Count > 0)
        {
            w.AttackMove(_groupMoveBuffer, destination, tuning.WaveStoppingDistance);
        }
    }

    /// <summary>The wave's target and where it stands: a local threat, the enemy HQ in reach, nearby infrastructure, else the enemy HQ.</summary>
    private (EntityId Target, Vector3 Position)? SelectAttackGroupTarget(BotWorld w)
    {
        BotTuningRecord tuning = w.Tuning;
        BuildingState? enemyHq = w.FindNearestEnemyHq();
        Vector3 groupCentroid = ComputeActiveGroupCentroid(w);

        w.GetVisibleEnemyRobots(_visibleEnemyRobotsBuffer);
        w.GetVisibleEnemyBuildings(_visibleEnemyBuildingsBuffer);

        (EntityId, Vector3)? bestThreat = null;
        float bestThreatDistSqr = float.MaxValue;
        foreach (RobotState enemy in _visibleEnemyRobotsBuffer)
        {
            if (enemy.Definition != BotDefinitions.CombatRobot || !IsNearAnyAttacker(w, enemy.Position, tuning.LocalThreatRadius))
            {
                continue;
            }

            float distSqr = BotWorld.HorizontalSqrDistance(enemy.Position, groupCentroid);
            if (distSqr < bestThreatDistSqr)
            {
                bestThreatDistSqr = distSqr;
                bestThreat = (enemy.Id, enemy.Position);
            }
        }

        foreach (BuildingState enemyBuilding in _visibleEnemyBuildingsBuffer)
        {
            if (enemyBuilding.Definition != BotDefinitions.Turret || !IsNearAnyAttacker(w, enemyBuilding.Position, tuning.LocalThreatRadius))
            {
                continue;
            }

            float distSqr = BotWorld.HorizontalSqrDistance(enemyBuilding.Position, groupCentroid);
            if (distSqr < bestThreatDistSqr)
            {
                bestThreatDistSqr = distSqr;
                bestThreat = (enemyBuilding.Id, enemyBuilding.Position);
            }
        }

        if (bestThreat != null)
        {
            return bestThreat;
        }

        if (enemyHq != null
            && IsNearAnyAttacker(w, enemyHq.Position, tuning.RouteTargetRadius)
            && w.Match.Fog.CanTarget(w.Side, enemyHq.Id))
        {
            return (enemyHq.Id, enemyHq.Position);
        }

        BuildingState? bestInfra = null;
        float bestInfraDistSqr = float.MaxValue;
        foreach (BuildingState enemyBuilding in _visibleEnemyBuildingsBuffer)
        {
            if (!enemyBuilding.IsOperational || (!w.IsResourceStation(enemyBuilding) && !w.IsFactory(enemyBuilding)))
            {
                continue;
            }

            if (!IsNearAnyAttacker(w, enemyBuilding.Position, tuning.RouteTargetRadius))
            {
                continue;
            }

            float distSqr = BotWorld.HorizontalSqrDistance(enemyBuilding.Position, groupCentroid);
            if (distSqr < bestInfraDistSqr)
            {
                bestInfraDistSqr = distSqr;
                bestInfra = enemyBuilding;
            }
        }

        if (bestInfra != null)
        {
            return (bestInfra.Id, bestInfra.Position);
        }

        return enemyHq != null ? (enemyHq.Id, enemyHq.Position) : null;
    }

    private Vector3 ComputeActiveGroupCentroid(BotWorld w)
    {
        Vector3 sum = Vector3.Zero;
        int count = 0;
        foreach (EntityId id in _attackGroup)
        {
            if (w.Robot(id) is { IsAlive: true } r && !BotWorld.IsRearming(r.Combat))
            {
                sum += r.Position;
                count++;
            }
        }

        if (count > 0)
        {
            return sum / count;
        }

        foreach (EntityId id in _attackGroup)
        {
            if (w.Robot(id) is { IsAlive: true } r)
            {
                return r.Position;
            }
        }

        return Vector3.Zero;
    }

    private bool IsNearAnyAttacker(BotWorld w, Vector3 worldPos, float radius)
    {
        float radiusSqr = radius * radius;
        foreach (EntityId id in _attackGroup)
        {
            if (w.Robot(id) is { IsAlive: true } r && !BotWorld.IsRearming(r.Combat)
                && BotWorld.HorizontalSqrDistance(r.Position, worldPos) <= radiusSqr)
            {
                return true;
            }
        }

        return false;
    }
}
