using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;
using NexusClash.World.Clearing;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>The button of the selection panel with which selected Workers clear ground, in a world where something grows or stands on it.</summary>
public sealed partial class SelectionPanelView
{
    [Export] private UiButton _clearButton = null!;

    /// <summary>Raised when the player clicks it.</summary>
    public event Action? ClearRequested;

    public UiButton ClearButton => _clearButton;

    private void RefreshClearButton(IReadOnlyList<UnitView>? views) =>
        UiKit.SetActive(_clearButton, _side != null && views?.Any(unit => unit.Side == _side.Side && Clearers.Has(_match, unit)) == true);

    /// <summary>What still stands in the way of Construction <paramref name="site"/>, as far as the player knows; null before the match has a view.</summary>
    private ClearingPreview? ClearedFirst(BuildingView site) => _match is { LastView: MatchView view, Definitions: MatchDefinitions definitions } match
        ? ClearingPreview.ForSite(view, definitions, match.StartSettings(), site)
        : null;

    /// <summary>Connected to the button in selection_panel.tscn.</summary>
    public void OnClearClicked()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        ClearRequested?.Invoke();
    }
}
