using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Screens.Title;

/// <summary>The Map events of Match setup: a row among those of the economy opens the <see cref="MapEventsDialog"/>, for the Host to change and for a Guest to read.</summary>
public sealed partial class MatchSetupPanel
{
    [Export] private MapEventsDialog _mapEventsDialog = null!;

    public MapEventsDialog MapEventsDialog => _mapEventsDialog;

    private void ConnectMapEvents()
    {
        _economyRows.EventsRow.Opened += OpenMapEvents;
        _mapEventsDialog.SettingsChosen += events => Choose(Settings with { Economy = Settings.Economy with { Events = events } });
        _mapEventsDialog.CloseRequested += CloseMapEvents;
    }

    private void OpenMapEvents()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _mapEventsDialog.Open();
    }

    private void CloseMapEvents()
    {
        if (_mapEventsDialog.IsOpen)
        {
            _mapEventsDialog.Visible = false;
            _economyRows.EventsRow.Button.GrabFocus();
        }
    }

    private void RefreshMapEvents(MatchModeDefinition? mode)
    {
        if (mode?.Events != null)
        {
            _mapEventsDialog.Refresh(mode.Events, Settings.Economy.Events, Settings.Environment, Settings.Format);
        }
    }
}
