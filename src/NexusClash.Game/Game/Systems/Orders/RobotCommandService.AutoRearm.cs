using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;

namespace NexusClash.Systems.Orders;

/// <summary>The Auto-rearm toggle: an Order that turns each selected Combat robot's Auto-rearm on or off.</summary>
public static partial class RobotCommandService
{
    public const string OnlyCombatRobotsHaveAutoRearm = OrderRejectionText.OnlyCombatRobotsHaveAutoRearm;

    /// <summary>
    /// Turns Auto-rearm on or off for every Combat robot in <paramref name="robots"/>; Workers are refused.
    /// The robots' current Orders and Order queues are left as they are.
    /// </summary>
    public static AutoRearmOrderResult IssueSetAutoRearmOrder(IReadOnlyList<Robot>? robots, bool enabled, MatchController? match = null)
    {
        OrderSummary summary = Submit(robots, match, null, list => MatchOrders.SetAutoRearm(list, enabled));
        return new AutoRearmOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }

    /// <summary>
    /// The setting a toggle gives <paramref name="robots"/>: on unless every Combat robot among them
    /// already has it on, so a mixed selection turns on together.
    /// </summary>
    public static bool AutoRearmToggleTarget(IReadOnlyList<Robot> robots)
    {
        foreach (Robot robot in robots)
        {
            if (robot != null && GodotObject.IsInstanceValid(robot) && robot.Combat != null && !robot.Combat.AutoRearm)
            {
                return true;
            }
        }

        return false;
    }
}
