using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;

namespace NexusClash.Player;

/// <summary>
/// Space: center once on the selection (the centroid of the selected Robots, or the selected building),
/// or on the HQ when nothing is selected. The camera doesn't follow afterwards.
/// </summary>
public sealed partial class RtsCameraController
{
    private SelectionManager? _selection;

    /// <summary>Gives the camera the local player's selection, so Space can center on it.</summary>
    public void SetSelection(SelectionManager? playerSelection)
    {
        _selection = playerSelection;
    }

    /// <summary>Centers once on the selected Robots or building, or on the HQ when nothing is selected.</summary>
    public void CenterOnSelectionOrHq()
    {
        if (TryGetSelectionFocus(out Vector3 selectionFocus))
        {
            CenterOn(selectionFocus);
            return;
        }

        CenterOnPlayerHq();
    }

    private bool TryGetSelectionFocus(out Vector3 focus)
    {
        focus = Vector3.Zero;
        if (_selection == null)
        {
            return false;
        }

        IReadOnlyList<Robot> robots = _selection.SelectedRobots;
        int count = 0;
        Vector3 sum = Vector3.Zero;
        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive || !robot.IsInsideTree())
            {
                continue;
            }

            sum += robot.GlobalPosition;
            count++;
        }

        if (count > 0)
        {
            focus = sum / count;
            return true;
        }

        Building? building = _selection.SelectedBuilding;
        if (building != null && GodotObject.IsInstanceValid(building) && building.IsAlive && building.IsInsideTree())
        {
            focus = building.GlobalPosition;
            return true;
        }

        return false;
    }
}
