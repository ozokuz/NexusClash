using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Systems.Movement;

namespace NexusClash.Match;

/// <summary>
/// Robot movement in the simulation tick (ADR 0009, spike #127): after every Robot, building and
/// Bot has ticked, each Robot picks its path velocity, <see cref="RobotAvoidance"/> bends them all
/// around each other at once, and then every Robot moves. Robots go in NetId order throughout.
/// </summary>
public sealed partial class MatchController
{
    private readonly List<Robot> movingRobots = new();
    private RobotAvoidance? avoidance;
    private int navigationVersion;

    /// <summary>How many times the navigation mesh has been rebaked in this match.</summary>
    public int NavigationVersion => navigationVersion;

    private void TickMovement(float dt)
    {
        avoidance ??= new RobotAvoidance((config ?? MatchConfig.LoadDefault()).Avoidance);
        movingRobots.Clear();
        foreach (SideId sideId in Sides)
        {
            if (!sides.TryGetValue(sideId, out SideState? side))
            {
                continue;
            }

            foreach (Robot robot in side.Robots)
            {
                if (GodotObject.IsInstanceValid(robot) && robot.IsInsideTree() && robot.IsAlive
                    && !robot.IsNetworkProxy && robot.Mover != null)
                {
                    movingRobots.Add(robot);
                }
            }
        }

        movingRobots.Sort(static (a, b) => a.NetId.CompareTo(b.NetId));
        avoidance.Clear();
        foreach (Robot robot in movingRobots)
        {
            avoidance.Add(robot.Mover!.PrepareAvoidance(robot.NetId, navigationVersion));
        }

        avoidance.Resolve(dt);
        foreach (Robot robot in movingRobots)
        {
            robot.Mover!.ApplyAvoidedMovement(dt);
        }
    }
}
