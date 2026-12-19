using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Rearming: a Combat robot walks to a finished Munitions Factory of its Side (one it was sent to,
/// or the nearest it can reach), fills its Magazine from the Side's Ammo, waits there while the
/// Stockpile is short, then goes back to the target it was attacking.
/// </summary>
public sealed partial class Match
{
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

            inReach = DistanceToEdge(factory, robot.Position) <= combat.RearmReach + Definitions.Rules.RearmReachTolerance;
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
            robot.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.CombatStoppingDistance);
        }

        return CombatOrderRejection.None;
    }

    /// <summary>Sends Combat robot <paramref name="id"/> to Rearm, keeping its current target to attack after; false when no Munitions Factory can be reached.</summary>
    public bool BeginRearm(EntityId id)
    {
        return _robotsById.TryGetValue(id, out RobotState? robot) && robot.IsAlive && robot.Combat != null
            && BeginRearming(robot, robot.Combat, robot.Combat.Target.IsLive ? robot.Combat.Target.Id : EntityId.None);
    }

    private bool IsMunitionsFactory(BuildingState building) => Definitions.GetBuilding(building.Definition).IsMunitionsFactory;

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

        if (DistanceToEdge(station, robot.Position) <= combat.RearmReach + Definitions.Rules.RearmReachTolerance)
        {
            robot.Mover.Stop(this);
            TryReload(robot, combat);
            return;
        }

        if (!robot.Mover.IsMoving && combat.RepathCooldown <= 0f)
        {
            combat.RepathCooldown = Definitions.Rules.CombatRepathSeconds;
            if (TryFindInteractionPoint(robot, station.Position, station.Footprint, combat.RearmReach, out Vector3 point, out Vector3[]? path))
            {
                robot.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.CombatStoppingDistance);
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
            robot.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.CombatStoppingDistance);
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
            if (DistanceToEdge(candidate, from) <= combat.RearmReach + Definitions.Rules.RearmReachTolerance)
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
        var at = GoodsContext.At(robot.Position);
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
}
