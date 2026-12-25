using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;

namespace NexusClash.Player;

/// <summary>The Auto-rearm toggle from the local player: the hotkey and the selection panel button.</summary>
public sealed partial class HumanPlayerInput
{
    private readonly List<Unit> _autoRearmBuffer = new();

    /// <summary>
    /// Toggles Auto-rearm on the selected Combat units: on for all of them unless every one already has
    /// it on, then off. False when the selection has no Combat unit of the local player's.
    /// </summary>
    public bool ToggleAutoRearmOnSelection()
    {
        if (!_selection.HasUnitSelection || IsSpectating)
        {
            return false;
        }

        _autoRearmBuffer.Clear();
        foreach (Unit unit in _selection.SelectedUnits)
        {
            if (unit != null && GodotObject.IsInstanceValid(unit) && unit.IsAlive && unit.HasMagazine && unit.Side == LocalSide)
            {
                _autoRearmBuffer.Add(unit);
            }
        }

        if (_autoRearmBuffer.Count == 0)
        {
            return false;
        }

        return IssueSetAutoRearmOrderForLocalPlayer(_autoRearmBuffer, UnitCommandService.AutoRearmToggleTarget(_autoRearmBuffer)).AnyAccepted;
    }

    public AutoRearmOrderResult IssueSetAutoRearmOrderForLocalPlayer(IReadOnlyList<Unit> units, bool enabled)
    {
        if (units == null || units.Count == 0)
        {
            return new AutoRearmOrderResult(0, 0, "No Units selected");
        }

        if (IsSpectating)
        {
            return new AutoRearmOrderResult(0, units.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new AutoRearmOrderResult(0, units.Count, "Match not ready");
        }

        AutoRearmOrderResult result = UnitCommandService.IssueSetAutoRearmOrder(units, enabled, ActiveMatch);
        if (!result.AnyAccepted)
        {
            OrderRefused?.Invoke(string.IsNullOrEmpty(result.FailureReason) ? "Cannot change Auto-rearm" : result.FailureReason);
        }

        return result;
    }
}
