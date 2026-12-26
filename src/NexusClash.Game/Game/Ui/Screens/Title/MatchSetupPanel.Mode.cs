using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Match setup's Match mode, above the Format. The Host picks among the modes that are offered; with
/// only one, the row is disabled but still says what it is. A Guest sees whichever mode the Host is in.
/// </summary>
public sealed partial class MatchSetupPanel
{
    [Export] private MatchDropdownRow _modeRow = null!;

    /// <summary>The Match modes the row lists, in item order.</summary>
    private IReadOnlyList<MatchModeDefinition> _modeChoices = [];

    public MatchDropdownRow ModeRow => _modeRow;

    /// <summary>Has the Host play with <paramref name="settings"/>, also in a Match mode the row doesn't offer yet: how the LAN loopback starts one.</summary>
    internal void PlayUnlisted(MatchSettings settings) => Choose(settings, click: false);

    private void ShowModeChoices()
    {
        _modeChoices = IsGuestView ? MatchConfig.AvailableModes : MatchConfig.OfferedModes;
        _modeRow.SetItems([.. _modeChoices.Select(mode => mode.DisplayName)]);
        _modeRow.SetDescriptions(index => MatchSettingsDescriptions.Mode(_modeChoices[index]));
        _modeRow.SetReadOnly(IsGuestView || _modeChoices.Count < 2);
    }

    private void RefreshModeRow() => _modeRow.Select(_modeChoices.ToList().FindIndex(mode => mode.Id == Settings.Mode.Value));

    private void OnModeChosen(int index) => Choose(Presets.ApplyMode(Settings, new DefinitionId(_modeChoices[index].Id)));
}
