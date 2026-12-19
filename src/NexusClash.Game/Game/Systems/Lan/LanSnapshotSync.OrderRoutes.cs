using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;

namespace NexusClash.Systems.Lan;

internal sealed partial class LanSnapshotSync
{
    /// <summary>
    /// Adds where <paramref name="side"/>'s Robots' Orders lead, for the Guest holding that Seat: it
    /// has no Order queue or navigation path of its own to draw Path markers (#138) from.
    /// </summary>
    private static void AddOrderRoutesToSnapshot(MatchController match, LanStateSnapshot target, SideId side)
    {
        IReadOnlyList<Robot> robots = match.GetRobots(side);
        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive || robot.NetId <= 0)
            {
                continue;
            }

            RobotOrderRoute route = robot.DescribeOrderRoute();
            if (!route.IsEmpty)
            {
                target.GuestOrderRoutes.Add(new LanRobotOrderRoute(robot.NetId, route));
            }
        }
    }

    /// <summary>Gives each of the Guest's own Robots the route the Host sent, and an empty one to the rest.</summary>
    private static void ApplyOrderRoutesOnGuest(MatchController match, List<LanRobotOrderRoute> routes)
    {
        if (!match.HoldsSeat)
        {
            return;
        }

        Dictionary<int, RobotOrderRoute> byNetId = new(routes.Count);
        foreach (LanRobotOrderRoute entry in routes)
        {
            byNetId[entry.RobotNetId] = entry.Route;
        }

        foreach (Robot robot in match.GetRobots(match.LocalSide))
        {
            if (GodotObject.IsInstanceValid(robot))
            {
                robot.ApplyReplicatedOrderRoute(byNetId.TryGetValue(robot.NetId, out RobotOrderRoute? route) ? route : RobotOrderRoute.None);
            }
        }
    }
}
