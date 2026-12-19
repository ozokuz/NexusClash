using Godot;
using NexusClash.App;
using NexusClash.Entities.Robots;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The multi-Robot tiles of the selection panel: a click on a Robot's tile selects only that
/// Robot, a Shift+click removes it from the selection.
/// </summary>
public sealed partial class SelectionPanelView
{
    [Export] private RobotTileGrid robotTiles = null!;

    public RobotTileGrid Tiles => robotTiles;

    private void OnRobotTileClicked(Robot robot, bool shiftHeld)
    {
        if (selection == null || robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        if (shiftHeld)
        {
            selection.ToggleRobot(robot);
        }
        else
        {
            selection.SelectSingleRobot(robot);
        }

        RefreshNow();
    }
}
