using Godot;
using NexusClash.App;
using NexusClash.Simulation.Matches;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The multi-Unit tiles of the selection panel: a click on a Unit's tile selects only that
/// Unit, a click with <see cref="Player.GameActions.AddModifier"/> removes it from the selection.
/// </summary>
public sealed partial class SelectionPanelView
{
    [Export] private UnitTileGrid _unitTiles = null!;

    public UnitTileGrid Tiles => _unitTiles;

    private void OnUnitTileClicked(EntityId unit, bool addHeld)
    {
        if (_selection == null || !_selection.Contains(unit))
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        if (addHeld)
        {
            _selection.RemoveUnit(unit);
        }
        else
        {
            _selection.KeepOnly([unit]);
        }

        RefreshNow();
    }
}
