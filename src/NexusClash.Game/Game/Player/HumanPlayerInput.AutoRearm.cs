using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;

namespace NexusClash.Player;

/// <summary>The Auto-rearm toggle from the local player: the hotkey and the selection panel button.</summary>
public sealed partial class HumanPlayerInput
{
    private readonly List<Robot> _autoRearmBuffer = new();

    /// <summary>
    /// Toggles Auto-rearm on the selected Combat robots: on for all of them unless every one already has
    /// it on, then off. False when the selection has no Combat robot of the local player's.
    /// </summary>
    public bool ToggleAutoRearmOnSelection()
    {
        if (!_selection.HasRobotSelection || IsSpectating)
        {
            return false;
        }

        _autoRearmBuffer.Clear();
        foreach (Robot robot in _selection.SelectedRobots)
        {
            if (robot != null && GodotObject.IsInstanceValid(robot) && robot.IsAlive && robot.Combat != null && robot.Side == LocalSide)
            {
                _autoRearmBuffer.Add(robot);
            }
        }

        if (_autoRearmBuffer.Count == 0)
        {
            return false;
        }

        return IssueSetAutoRearmOrderForLocalPlayer(_autoRearmBuffer, RobotCommandService.AutoRearmToggleTarget(_autoRearmBuffer)).AnyAccepted;
    }

    public AutoRearmOrderResult IssueSetAutoRearmOrderForLocalPlayer(IReadOnlyList<Robot> robots, bool enabled)
    {
        if (robots == null || robots.Count == 0)
        {
            return new AutoRearmOrderResult(0, 0, "No Robots selected");
        }

        if (IsSpectating)
        {
            return new AutoRearmOrderResult(0, robots.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new AutoRearmOrderResult(0, robots.Count, "Match not ready");
        }

        if (lan != null && lan.IsLanGuest)
        {
            ActiveMatch?.LanSync?.SendSetAutoRearmToHost(robots, enabled);
            return new AutoRearmOrderResult(robots.Count, 0, string.Empty);
        }

        AutoRearmOrderResult result = RobotCommandService.IssueSetAutoRearmOrder(robots, enabled, ActiveMatch);
        if (!result.AnyAccepted)
        {
            OrderRefused?.Invoke(string.IsNullOrEmpty(result.FailureReason) ? "Cannot change Auto-rearm" : result.FailureReason);
        }

        return result;
    }
}
