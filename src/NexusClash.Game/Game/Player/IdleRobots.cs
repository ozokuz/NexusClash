using System.Collections.Generic;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Player;

/// <summary>Finds a Side's Idle Robots, in the match's Robot order, for the Idle finder.</summary>
public static class IdleRobots
{
    /// <summary>Fills <paramref name="into"/> with the Side's Idle Robots, only those of <paramref name="type"/> when given.</summary>
    public static void Collect(MatchController match, SideId side, DefinitionId? type, List<Robot> into)
    {
        into.Clear();
        IReadOnlyList<Robot> robots = match.GetRobots(side);
        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if ((type == null || robot.Type == type) && robot.IsIdle(match))
            {
                into.Add(robot);
            }
        }
    }

    /// <summary>Counts the Side's Idle Robots of <paramref name="type"/>.</summary>
    public static int Count(MatchController match, SideId side, DefinitionId type)
    {
        int count = 0;
        IReadOnlyList<Robot> robots = match.GetRobots(side);
        for (int i = 0; i < robots.Count; i++)
        {
            if (robots[i].Type == type && robots[i].IsIdle(match))
            {
                count++;
            }
        }

        return count;
    }
}
