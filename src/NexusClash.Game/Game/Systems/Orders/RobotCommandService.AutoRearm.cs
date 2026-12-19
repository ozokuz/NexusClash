using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;

namespace NexusClash.Systems.Orders;

/// <summary>The Auto-rearm toggle: an Order that turns each selected Combat robot's Auto-rearm on or off.</summary>
public static partial class RobotCommandService
{
    public const string OnlyCombatRobotsHaveAutoRearm = "Only Combat robots have Auto-rearm";

    /// <summary>
    /// Turns Auto-rearm on or off for every Combat robot in <paramref name="robots"/>; Workers are refused.
    /// The robots' current Orders and Order queues are left as they are.
    /// </summary>
    public static AutoRearmOrderResult IssueSetAutoRearmOrder(IReadOnlyList<Robot>? robots, bool enabled, MatchController? match = null)
    {
        if (robots == null || robots.Count == 0)
        {
            return new AutoRearmOrderResult(0, 0, "No Robots selected");
        }

        MatchController? controller = match ?? MatchController.FindFor(robots[0]);
        if (controller != null && controller.HasMatchEnded)
        {
            return new AutoRearmOrderResult(0, robots.Count, "Match has ended");
        }

        controller?.RecordOrder(MatchOrder.SetAutoRearm(robots, enabled));

        int accepted = 0;
        int rejected = 0;
        HashSet<Robot> seen = new();
        foreach (Robot robot in robots)
        {
            if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive || !seen.Add(robot))
            {
                continue;
            }

            if (robot.Combat == null)
            {
                rejected++;
                continue;
            }

            robot.Combat.SetAutoRearm(enabled);
            accepted++;
        }

        string failure = rejected > 0 ? OnlyCombatRobotsHaveAutoRearm : accepted == 0 ? "No valid Robots selected" : string.Empty;
        return new AutoRearmOrderResult(accepted, rejected, failure);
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
