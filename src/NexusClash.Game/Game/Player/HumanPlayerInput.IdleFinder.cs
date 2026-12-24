using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Player;

/// <summary>
/// The Idle finder: I selects the next Idle Robot and centers the camera on it, Shift+I selects all
/// Idle Robots, and the HUD's Idle counts select the Idle Robots of one type. Local UI only.
/// </summary>
public sealed partial class HumanPlayerInput
{
    private readonly List<Robot> _idleRobotBuffer = new();
    private Robot? _lastCycledIdleRobot;

    /// <summary>Selects every Idle Robot of the local Side, only those of <paramref name="type"/> when given.</summary>
    public bool SelectIdleRobots(DefinitionId? type, MatchController? match = null)
    {
        match ??= ActiveMatch;
        if (match == null || match.IsSpectating)
        {
            return false;
        }

        IdleRobots.Collect(match, LocalSide, type, _idleRobotBuffer);
        if (_idleRobotBuffer.Count == 0)
        {
            return false;
        }

        _selection.ReplaceWithRobots(_idleRobotBuffer);
        return true;
    }

    /// <summary>Selects the Idle Robot after the last one cycled to, wrapping around, and centers the camera on it.</summary>
    private bool CycleIdleRobot(MatchController match)
    {
        IdleRobots.Collect(match, LocalSide, null, _idleRobotBuffer);
        if (_idleRobotBuffer.Count == 0)
        {
            return false;
        }

        Robot next = _idleRobotBuffer[NextIdleIndex(match)];
        _lastCycledIdleRobot = next;
        _selection.SelectSingleRobot(next);
        if (_mainCamera is RtsCameraController camera)
        {
            camera.CenterOn(next.GlobalPosition);
        }

        return true;
    }

    /// <summary>
    /// The first Idle Robot that comes after the last cycled one in the match's Robot order, so the cycle
    /// carries on when that Robot is no longer Idle.
    /// </summary>
    private int NextIdleIndex(MatchController match)
    {
        if (_lastCycledIdleRobot == null || !GodotObject.IsInstanceValid(_lastCycledIdleRobot))
        {
            return 0;
        }

        IReadOnlyList<Robot> robots = match.GetRobots(LocalSide);
        int lastPosition = IndexOf(robots, _lastCycledIdleRobot);
        if (lastPosition < 0)
        {
            return 0;
        }

        for (int i = 0; i < _idleRobotBuffer.Count; i++)
        {
            if (IndexOf(robots, _idleRobotBuffer[i]) > lastPosition)
            {
                return i;
            }
        }

        return 0;
    }

    private static int IndexOf(IReadOnlyList<Robot> robots, Robot robot)
    {
        for (int i = 0; i < robots.Count; i++)
        {
            if (robots[i] == robot)
            {
                return i;
            }
        }

        return -1;
    }
}
