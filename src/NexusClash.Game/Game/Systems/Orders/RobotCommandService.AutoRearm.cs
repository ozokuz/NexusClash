using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;

namespace NexusClash.Systems.Orders;

/// <summary>The Auto-rearm toggle: an Order that turns Auto-rearm on or off for each selected Robot with a Magazine.</summary>
public static partial class RobotCommandService
{
    /// <summary>
    /// Turns Auto-rearm on or off for every Robot in <paramref name="robots"/> with a Magazine; the others are refused.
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
            if (robot != null && GodotObject.IsInstanceValid(robot) && robot.HasMagazine && robot.ShownDetail is not { AutoRearm: true })
            {
                return true;
            }
        }

        return false;
    }
}
