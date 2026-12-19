using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Bot;

/// <summary>The Bot keeps Auto-rearm on for its Combat robots, through the same Order a player gives.</summary>
public sealed partial class BotController
{
    private readonly List<Robot> _autoRearmOffRobots = new();

    /// <summary>Turns Auto-rearm on, in one Order, for every live Combat robot of the Side that has it off.</summary>
    private static void KeepAutoRearmOn(MatchController controller, SideState side, List<Robot> scratch)
    {
        scratch.Clear();
        foreach (Robot robot in side.Robots)
        {
            if (robot != null && GodotObject.IsInstanceValid(robot) && robot.IsAlive && robot.Combat != null && !robot.Combat.AutoRearm)
            {
                scratch.Add(robot);
            }
        }

        if (scratch.Count > 0)
        {
            RobotCommandService.IssueSetAutoRearmOrder(scratch, true, controller);
        }
    }
}
