using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Drives a launched attack wave with Attack-move Orders, as a player would: the wave heads for its
/// target and fights what it meets on the way. Its units have Auto-rearm on, so an empty Magazine
/// sends one to Rearm and back into the Attack-move by itself.
/// </summary>
internal sealed partial class BotCombatDirector
{
    private readonly List<EntityId> _emptyMagazineBuffer = new();

    /// <summary>What the wave goes for because of an Oath; none when it picks its target as always.</summary>
    private EntityId _oathTarget;

    /// <summary>How long a wave that found no way does what it was told last. It bounds the searches, and no tuning.</summary>
    private const float LookAgainSeconds = 4f;

    private long _waysClosedUntil;

    private void DriveAttackGroup(BotWorld w)
    {
        BotTuningRecord tuning = w.Tuning;
        if (_oaths.Ground is Vector3 ground && _attackGroup.Count >= _oaths.GroundCount)
        {
            HoldGround(w, ground);
            return;
        }

        if (SelectAttackGroupTarget(w) is not (EntityId target, Vector3 destination))
        {
            return;
        }

        NoteWave((target, destination, ComputeActiveGroupCentroid(w)));
        bool goesStraight = target == _oathTarget || GoesStraightFor(w, target);
        float retargetSqr = tuning.WaveRetargetDistance * tuning.WaveRetargetDistance;
        _groupMoveBuffer.Clear();
        _emptyMagazineBuffer.Clear();
        foreach (EntityId id in _attackGroup)
        {
            if (_hero.IsTravelling(id) || w.Unit(id) is not { IsAlive: true } attacker)
            {
                continue;
            }

            if (attacker.Weapon is not WeaponState combat)
            {
                if (NeedsSending(attacker, destination, tuning.WaveRetargetDistance))
                {
                    _groupMoveBuffer.Add(id);
                }

                continue;
            }

            if (BotWorld.IsRearming(combat) || BotWorld.IsAttacking(combat, target) || _strikes.ContainsKey(id))
            {
                continue;
            }

            // It ran empty with nowhere to Rearm and stopped: Rearm it by Order once one stands.
            if (!combat.CanStrike)
            {
                if (combat.Order == CombatOrder.Idle && w.CanRearm(attacker))
                {
                    _emptyMagazineBuffer.Add(id);
                }

                continue;
            }

            // For an Oath only this target counts, and where Goods lie in stores: it passes by the others near it.
            if (goesStraight && BotWorld.HorizontalDistance(attacker.Position, destination) <= tuning.LocalThreatRadius)
            {
                w.ForUnit(MatchOrderKind.Attack, id, target);
                continue;
            }

            // One that dies of its strike would waste it on the first Worker on the way.
            if (w.Match.Stores != null && StrikesOnce(w, attacker))
            {
                if ((!attacker.Mover.IsMoving || BotWorld.HorizontalDistance(attacker.Mover.Destination, destination) > tuning.WaveRetargetDistance)
                    && !w.Move(id, destination, tuning.WaveStoppingDistance).Applied)
                {
                    _groupMoveBuffer.Add(id);
                }

                continue;
            }

            bool nearDestination = BotWorld.HorizontalSqrDistance(attacker.Position, destination) <= retargetSqr;
            if (combat.Order == CombatOrder.Idle && nearDestination)
            {
                // Arrived without meeting the target in weapon range: attack it outright.
                w.ForUnit(MatchOrderKind.Attack, id, target);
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
            w.ForUnits(MatchOrderKind.Rearm, _emptyMagazineBuffer, EntityId.None);
        }

        if (_groupMoveBuffer.Count > 0 && w.Match.Tick >= _waysClosedUntil
            && w.AttackMove(_groupMoveBuffer, destination, tuning.WaveStoppingDistance) is { Applied: false, Rejection: OrderRejection.DestinationUnreachable } && w.Fill is BotFillGround land)
        {
            // Something nobody has seen yet closes the way: they go and see it. Then its Workers know what to cut.
            _waysClosedUntil = w.Match.Tick + (long)(LookAgainSeconds * TickRate.TicksPerSecond);
            if (land.LastKnownOnWayTo(destination, new Vector2(BuildGrid.CellSize), tuning.WaveRetargetDistance) is Vector3 known)
            {
                w.AttackMove(_groupMoveBuffer, known, tuning.WaveStoppingDistance);
            }
        }
    }

    private void NoteWave((EntityId Target, Vector3 Destination, Vector3 Center)? wave)
    {
        WaveTarget = wave?.Target ?? EntityId.None;
        WaveDestination = wave?.Destination;
        WaveCenter = wave?.Center;
    }

    /// <summary>The wave's target and where it stands: a local threat, the enemy HQ in reach, nearby infrastructure, else the enemy HQ.</summary>
    private (EntityId Target, Vector3 Position)? SelectAttackGroupTarget(BotWorld w)
    {
        BotTuningRecord tuning = w.Tuning;
        BuildingState? enemyHq = w.FindNearestEnemyHq();
        Vector3 groupCentroid = ComputeActiveGroupCentroid(w);

        w.GetVisibleEnemyUnits(_visibleEnemyUnitsBuffer);
        w.GetVisibleEnemyBuildings(_visibleEnemyBuildingsBuffer);

        _oathTarget = EntityId.None;
        if (_oaths.PreferredTarget(w, position => IsNearAnyAttacker(w, position, tuning.RouteTargetRadius)) is (EntityId, Vector3) preferred)
        {
            _oathTarget = preferred.Item1;
            return preferred;
        }

        if (HqToFinish(w, enemyHq) is BuildingState falling)
        {
            return (falling.Id, falling.Position);
        }

        if (ThreatToGoOnWith(w) is (EntityId, Vector3) same)
        {
            return same;
        }

        (EntityId, Vector3)? bestThreat = null;
        float bestThreatDistSqr = float.MaxValue;
        foreach (UnitState enemy in _visibleEnemyUnitsBuffer)
        {
            if (!enemy.PicksTargets || !IsNearAnyAttacker(w, enemy.Position, tuning.LocalThreatRadius))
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
            if (!w.IsDefensive(enemyBuilding) || !IsNearAnyAttacker(w, enemyBuilding.Position, tuning.LocalThreatRadius))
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

        _threat = bestThreat?.Item1 ?? EntityId.None;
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
            if (w.Unit(id) is { IsAlive: true } r && !BotWorld.IsRearming(r.Weapon))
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
            if (w.Unit(id) is { IsAlive: true } r)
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
            if (w.Unit(id) is { IsAlive: true } r && !BotWorld.IsRearming(r.Weapon)
                && BotWorld.HorizontalSqrDistance(r.Position, worldPos) <= radiusSqr)
            {
                return true;
            }
        }

        return false;
    }
}
