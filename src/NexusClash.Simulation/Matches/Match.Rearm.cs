using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Rearming: a Combat robot walks to a finished building of its Side that offers the Good its
/// weapon fires, such as a Munitions Factory for Ammo (one it was sent to, or the nearest it can
/// reach), fills its Magazine from the Side's Goods, waits there while the Stockpile is short, then goes back to the target it was attacking.
/// </summary>
public sealed partial class Match
{
    /// <summary>Gives Combat robot <paramref name="id"/> a Rearm Order at <paramref name="station"/>, or the nearest reachable Munitions Factory when none.</summary>
    private CombatOrderRejection Rearm(EntityId id, EntityId station, bool matchEnded = false)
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
            if (!_buildingsById.TryGetValue(station, out BuildingState? factory) || !factory.IsAlive || !CanRearmAt(robot, factory))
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

    /// <summary>The Good <paramref name="robot"/>'s weapon fires; null for one that fires none.</summary>
    private DefinitionId? WeaponGoodOf(RobotState robot) => Definitions.GetRobot(robot.Definition).WeaponGood;

    /// <summary>True when <paramref name="building"/> is of a kind that offers the Good <paramref name="robot"/>'s weapon fires.</summary>
    private bool CanRearmAt(RobotState robot, BuildingState building) =>
        WeaponGoodOf(robot) is DefinitionId good && Definitions.GetBuilding(building.Definition).RearmGood == good;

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

        if (WeaponGoodOf(robot) is DefinitionId good && Goods.Available(robot.Side, GoodsContext.At(robot.Position), good) > 0)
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
            if (building.Side == robot.Side && building.IsOperational && CanRearmAt(robot, building))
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
        if (WeaponGoodOf(robot) is DefinitionId good)
        {
            int take = SimMath.Min(needed, Goods.Available(robot.Side, at, good));
            if (take > 0 && Goods.TryCharge(robot.Side, at, good, take))
            {
                combat.Ammo += take;
            }
        }

        if (IsRearmSatisfied(combat))
        {
            ResumeAfterRearm(robot, combat);
        }
        else
        {
            combat.Order = CombatOrder.WaitingForAmmo;
            combat.Stop = CombatStop.WaitingForAmmo;
            if (!robot.Mover.IsSteppingAside)
            {
                // A Robot waiting for Ammo that is stepping aside for a teammate carries on: Ammo reaches it anywhere.
                robot.Mover.Stop(this);
            }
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
        if (!robot.Mover.IsSteppingAside)
        {
            // A Robot stepping aside for a teammate when its Ammo arrives carries on to its place.
            robot.Mover.Stop(this);
        }
    }
}
