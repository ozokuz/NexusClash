using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Bot;

/// <summary>
/// Drives a launched attack wave with Attack-move Orders, as a player would: the wave heads for its
/// target and fights what it meets on the way. Its robots have Auto-rearm on, so an empty Magazine
/// sends one to Rearm and back into the Attack-move by itself.
/// </summary>
internal sealed partial class BotCombatDirector
{
    private readonly List<Robot> _emptyMagazineBuffer = new();

    private void DriveAttackGroup(SideId controlledSide, MatchController controller, BotTuningValues tuning)
    {
        SideEntity? target = SelectAttackGroupTarget(controlledSide, controller, tuning);
        if (target == null)
        {
            return;
        }

        Vector3 destination = BotQueries.GetWorldPosition(target);
        float retargetSqr = tuning.WaveRetargetDistance * tuning.WaveRetargetDistance;
        bool canRearm = BotQueries.CountOperationalBuildings(controller.GetSide(controlledSide), BuildingType.MunitionsFactory) > 0;
        _groupMoveBuffer.Clear();
        _emptyMagazineBuffer.Clear();
        for (int i = 0; i < _attackGroup.Count; i++)
        {
            Robot attacker = _attackGroup[i];
            if (attacker == null || !GodotObject.IsInstanceValid(attacker) || !attacker.IsAlive || attacker.Combat == null)
            {
                continue;
            }

            CombatRobotLogic combat = attacker.Combat;
            if (BotQueries.IsRearming(combat))
            {
                continue;
            }

            if (combat.State == CombatRobotState.Attacking && combat.ExplicitTarget == target)
            {
                continue;
            }

            // It ran empty with no Munitions Factory to go to and stopped: Rearm it by Order once one stands.
            if (attacker.CurrentAmmo <= 0)
            {
                if (canRearm && combat.State == CombatRobotState.Idle)
                {
                    _emptyMagazineBuffer.Add(attacker);
                }

                continue;
            }

            bool nearDestination = BotQueries.HorizontalSqrDistance(BotQueries.GetWorldPosition(attacker), destination) <= retargetSqr;
            if (combat.State == CombatRobotState.Idle && nearDestination)
            {
                // Arrived without meeting the target in weapon range: attack it outright.
                RobotCommandService.IssueAttackOrder(attacker, target, controller);
                continue;
            }

            if (combat.State == CombatRobotState.AttackMoving
                && BotQueries.HorizontalSqrDistance(combat.AttackMovePoint, destination) <= retargetSqr)
            {
                continue;
            }

            _groupMoveBuffer.Add(attacker);
        }

        if (_emptyMagazineBuffer.Count > 0)
        {
            RobotCommandService.IssueRearmOrder(_emptyMagazineBuffer, null, controller);
        }

        if (_groupMoveBuffer.Count > 0)
        {
            RobotCommandService.IssueAttackMoveOrder(_groupMoveBuffer, destination, stoppingDistance: tuning.WaveStoppingDistance);
        }
    }
}
