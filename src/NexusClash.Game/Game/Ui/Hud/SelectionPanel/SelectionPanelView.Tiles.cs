using Godot;
using NexusClash.App;
using NexusClash.Simulation.Matches;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The multi-Robot tiles of the selection panel: a click on a Robot's tile selects only that
/// Robot, a Shift+click removes it from the selection.
/// </summary>
public sealed partial class SelectionPanelView
{
    [Export] private RobotTileGrid _robotTiles = null!;

    public RobotTileGrid Tiles => _robotTiles;

    private void OnRobotTileClicked(EntityId robot, bool shiftHeld)
    {
        if (_selection == null || !_selection.Contains(robot))
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        if (shiftHeld)
        {
            _selection.RemoveRobot(robot);
        }
        else
        {
            _selection.KeepOnly([robot]);
        }

        RefreshNow();
    }
}
