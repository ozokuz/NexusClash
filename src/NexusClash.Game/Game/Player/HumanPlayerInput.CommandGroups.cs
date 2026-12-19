using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;

namespace NexusClash.Player;

/// <summary>
/// Command group hotkeys: Ctrl+digit sets, Shift+digit adds, digit recalls. The digits pick buildings only
/// right after B (see HandleHotkey).
/// </summary>
public sealed partial class HumanPlayerInput
{
    private readonly CommandGroups commandGroups = new();
    private readonly List<Robot> commandGroupBuffer = new();
    private bool isBuildMenuArmed;
    private int lastRecalledGroup = -1;
    private ulong lastRecallMsec;

    /// <summary>A second press of the same digit within this many seconds also centers the camera on the group.</summary>
    [Export] private float doubleTapSeconds = 0.4f;

    public CommandGroups CommandGroups => commandGroups;

    private bool HandleCommandGroupKey(int index, bool shiftHeld, bool ctrlHeld)
    {
        List<Robot> selected = OwnSelectedRobots();
        if (ctrlHeld)
        {
            commandGroups.Set(index, selected);
            return true;
        }

        if (shiftHeld)
        {
            if (selected.Count == 0)
            {
                return false;
            }

            commandGroups.Add(index, selected);
            return true;
        }

        IReadOnlyList<Robot> group = commandGroups.Get(index);
        if (group.Count == 0)
        {
            return false;
        }

        ulong now = Time.GetTicksMsec();
        bool isDoubleTap = index == lastRecalledGroup && now - lastRecallMsec <= (ulong)(doubleTapSeconds * 1000f);
        lastRecalledGroup = isDoubleTap ? -1 : index;
        lastRecallMsec = now;

        selection.ReplaceWithRobots(group);
        if (isDoubleTap && mainCamera is RtsCameraController camera)
        {
            camera.CenterOn(GroupCentre(group));
        }

        return true;
    }

    /// <summary>Groups hold the player's own Robots only.</summary>
    private List<Robot> OwnSelectedRobots()
    {
        commandGroupBuffer.Clear();
        IReadOnlyList<Robot> selected = selection.SelectedRobots;
        for (int i = 0; i < selected.Count; i++)
        {
            if (selected[i].Side == SelectableSide)
            {
                commandGroupBuffer.Add(selected[i]);
            }
        }

        return commandGroupBuffer;
    }

    private static Vector3 GroupCentre(IReadOnlyList<Robot> group)
    {
        Vector3 sum = Vector3.Zero;
        for (int i = 0; i < group.Count; i++)
        {
            sum += group[i].GlobalPosition;
        }

        return sum / group.Count;
    }
}
