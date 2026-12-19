using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Systems.Movement;

namespace NexusClash.Match;

/// <summary>
/// Robot movement in the simulation tick (ADR 0009, spike #127): after every Robot, building and
/// Bot has ticked, each Robot picks its path velocity, <see cref="RobotAvoidance"/> bends them all
/// around each other at once, and then every Robot moves. Robots go in NetId order throughout.
/// </summary>
public sealed partial class MatchController
{
    private readonly List<Robot> _movingRobots = new();
    private RobotAvoidance? _avoidance;
    private int _navigationVersion;

    /// <summary>How many times the navigation mesh has been rebaked in this match.</summary>
    public int NavigationVersion => _navigationVersion;

    private void TickMovement(float dt)
    {
        _avoidance ??= new RobotAvoidance((_config ?? MatchConfig.LoadDefault()).Avoidance);
        _movingRobots.Clear();
        foreach (SideId sideId in Sides)
        {
            if (!_sides.TryGetValue(sideId, out SideState? side))
            {
                continue;
            }

            foreach (Robot robot in side.Robots)
            {
                if (GodotObject.IsInstanceValid(robot) && robot.IsInsideTree() && robot.IsAlive
                    && !robot.IsNetworkProxy && robot.Mover != null)
                {
                    _movingRobots.Add(robot);
                }
            }
        }

        _movingRobots.Sort(static (a, b) => a.NetId.CompareTo(b.NetId));
        _avoidance.Clear();
        foreach (Robot robot in _movingRobots)
        {
            _avoidance.Add(robot.Mover!.PrepareAvoidance(robot.NetId, _navigationVersion));
        }

        _avoidance.Resolve(dt);
        foreach (Robot robot in _movingRobots)
        {
            robot.Mover!.ApplyAvoidedMovement(dt);
        }
    }
}
