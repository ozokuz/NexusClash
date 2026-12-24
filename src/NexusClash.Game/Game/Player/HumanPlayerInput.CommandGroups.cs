using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;

namespace NexusClash.Player;

/// <summary>
/// Command group hotkeys: Ctrl+digit sets, Shift+digit adds, digit recalls. The digits pick buildings only
/// right after B (see HandleHotkey).
/// </summary>
public sealed partial class HumanPlayerInput
{
    private readonly CommandGroups _commandGroups = new();
    private readonly List<Unit> _commandGroupBuffer = new();
    private bool _isBuildMenuArmed;
    private int _lastRecalledGroup = -1;
    private ulong _lastRecallMsec;

    /// <summary>A second press of the same digit within this many seconds also centers the camera on the group.</summary>
    [Export] private float _doubleTapSeconds = 0.4f;

    public CommandGroups CommandGroups => _commandGroups;

    private bool HandleCommandGroupKey(int index, bool shiftHeld, bool ctrlHeld, MatchController match)
    {
        List<Unit> selected = OwnSelectedUnits();
        if (ctrlHeld)
        {
            _commandGroups.Set(index, selected);
            return true;
        }

        if (shiftHeld)
        {
            if (selected.Count == 0)
            {
                return false;
            }

            _commandGroups.Add(index, selected);
            return true;
        }

        IReadOnlyList<Unit> group = _commandGroups.Get(index, match);
        if (group.Count == 0)
        {
            return false;
        }

        ulong now = Time.GetTicksMsec();
        bool isDoubleTap = index == _lastRecalledGroup && now - _lastRecallMsec <= (ulong)(_doubleTapSeconds * 1000f);
        _lastRecalledGroup = isDoubleTap ? -1 : index;
        _lastRecallMsec = now;

        _selection.ReplaceWithUnits(group);
        if (isDoubleTap && _mainCamera is RtsCameraController camera)
        {
            camera.CenterOn(GroupCentre(group));
        }

        return true;
    }

    /// <summary>Groups hold the player's own Units only.</summary>
    private List<Unit> OwnSelectedUnits()
    {
        _commandGroupBuffer.Clear();
        IReadOnlyList<Unit> selected = _selection.SelectedUnits;
        for (int i = 0; i < selected.Count; i++)
        {
            if (selected[i].Side == SelectableSide)
            {
                _commandGroupBuffer.Add(selected[i]);
            }
        }

        return _commandGroupBuffer;
    }

    private static Vector3 GroupCentre(IReadOnlyList<Unit> group)
    {
        Vector3 sum = Vector3.Zero;
        for (int i = 0; i < group.Count; i++)
        {
            sum += group[i].GlobalPosition;
        }

        return sum / group.Count;
    }
}
