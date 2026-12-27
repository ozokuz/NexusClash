using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;

namespace NexusClash.Player;

/// <summary>
/// <see cref="GameActions.CenterCamera"/>: a tap centers once on the selection (the centroid of the selected Units, or the selected building),
/// or on the HQ when nothing is selected. As long as it is held the view stays centered on whatever is selected at the time, so it goes along with a new selection,
/// and it stops where it is once nothing is selected any more. Meanwhile only zooming and turning move the view.
/// </summary>
public sealed partial class RtsCameraController
{
    private SelectionManager? _selection;
    private bool _wasCenterHeld;

    /// <summary>It was pressed since the last frame, and maybe let go already.</summary>
    private bool _isCenterPressed;

    /// <summary>True from the press of <see cref="GameActions.CenterCamera"/> until it is let go.</summary>
    public bool IsFollowing { get; private set; }

    /// <summary>Gives the camera the local player's selection, so <see cref="GameActions.CenterCamera"/> can center on it.</summary>
    public void SetSelection(SelectionManager? playerSelection)
    {
        _selection = playerSelection;
    }

    /// <summary>Centers once on the selected Units or building, or on the HQ when nothing is selected.</summary>
    public void CenterOnSelectionOrHq()
    {
        if (TryGetSelectionFocus(out Vector3 selectionFocus))
        {
            CenterOn(selectionFocus);
            return;
        }

        CenterOnPlayerHq();
    }

    private void HandleCenter()
    {
        // Asked for each frame, so that whatever has the focus can't keep the press or the letting go to itself. A tap between two frames only the event tells of.
        bool isHeld = ControlBindings.Current.IsHeld(GameActions.CenterCamera);
        bool isPress = _isCenterPressed || (isHeld && !_wasCenterHeld);
        bool isFree = !UiGroups.IsKeyboardTaken(this) && !MatchFlowController.IsOverlayActiveIn(this);
        if (isPress && isFree)
        {
            IsFollowing = isHeld;
            CenterOnSelectionOrHq();
        }
        else if (!isHeld || !isFree)
        {
            IsFollowing = false;
        }
        else if (IsFollowing && TryGetSelectionFocus(out Vector3 focus))
        {
            CenterOn(focus);
        }

        _wasCenterHeld = isHeld;
        _isCenterPressed = false;
    }

    private bool TryGetSelectionFocus(out Vector3 focus)
    {
        focus = Vector3.Zero;
        if (_selection == null)
        {
            return false;
        }

        IReadOnlyList<Unit> units = _selection.SelectedUnits;
        int count = 0;
        Vector3 sum = Vector3.Zero;
        for (int i = 0; i < units.Count; i++)
        {
            Unit unit = units[i];
            if (unit == null || !GodotObject.IsInstanceValid(unit) || !unit.IsAlive || !unit.IsInsideTree())
            {
                continue;
            }

            sum += unit.GlobalPosition;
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
