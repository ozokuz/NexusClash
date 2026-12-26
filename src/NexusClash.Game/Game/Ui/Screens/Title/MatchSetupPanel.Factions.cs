using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// The Faction beside each Seat in Match setup: the Host opens the Faction picker from any Seat,
/// Bots included, and the focus returns to that Seat when the picker closes. A Guest sees the choice
/// read-only.
/// </summary>
public sealed partial class MatchSetupPanel
{
    [Export] private FactionPickerView _factionPicker = null!;

    /// <summary>The Factions the picker offers, in order; the first is the default.</summary>
    private IReadOnlyList<FactionDefinition> _factionChoices = [];

    /// <summary>The Seat the open Faction picker picks for.</summary>
    private SideId _pickingFor;

    public FactionPickerView FactionPicker => _factionPicker;

    /// <summary>Opens the Faction picker for <paramref name="side"/>'s Seat; ignored on a Guest.</summary>
    public void OpenFactionPicker(SideId side)
    {
        if (IsGuestView || (int)side >= Settings.Seats.Count)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _pickingFor = side;
        _factionPicker.Open(SeatRow(side).OptionName, _factionChoices, ShownFactionIndex(side));
    }

    /// <summary>Closes the Faction picker, if it is open, and returns the focus to the Seat it was opened from.</summary>
    public void CloseFactionPicker()
    {
        if (!_factionPicker.IsOpen)
        {
            return;
        }

        _factionPicker.Close();
        FactionField(_pickingFor).GrabFocus();
    }

    /// <summary>Picks <paramref name="faction"/> for <paramref name="side"/>'s Seat, as the Host would.</summary>
    public void ChooseFaction(SideId side, DefinitionId faction)
    {
        int index = FactionIndex(faction);
        if (IsGuestView || (int)side >= Settings.Seats.Count || index < 0 || index == FactionIndex(Settings.FactionOf(side)))
        {
            return;
        }

        Choose(Settings.WithFaction(side, faction, new DefinitionId(_factionChoices[0].Id)));
    }

    private void OnFactionPicked(int index)
    {
        CloseFactionPicker();
        ChooseFaction(_pickingFor, new DefinitionId(_factionChoices[index].Id));
    }

    /// <summary>The place of <paramref name="faction"/> (null: the default Faction) among those offered; -1 when it isn't.</summary>
    private int FactionIndex(DefinitionId? faction)
    {
        for (int i = 0; i < _factionChoices.Count; i++)
        {
            if (faction == null || _factionChoices[i].Id == faction.Value.Value)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The Faction shown beside <paramref name="side"/>'s Seat: the default one when its own isn't offered.</summary>
    private int ShownFactionIndex(SideId side) => Math.Max(0, FactionIndex(Settings.FactionOf(side)));

    /// <summary>Finds the available Factions, and hides the choice when there is only one.</summary>
    private void ShowFactionChoices()
    {
        _factionPicker.Close();
        _factionChoices = MatchConfig.AvailableFactions;
        foreach (SideId side in SideIds.All)
        {
            FactionField(side).Visible = _factionChoices.Count > 1;
        }
    }

    /// <summary>Describes Starting resources with the Factions in the Seats, each once, in Seat order.</summary>
    private void RefreshStartingResourcesTooltip()
    {
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        FactionDefinition[] factions = [.. SideIds.All.Take(Settings.Seats.Count).Select(side => _factionChoices[ShownFactionIndex(side)]).Distinct()];
        _startingResourcesRow.SetDescriptions(level => MatchSettingsDescriptions.StartingResources(rules, factions, (StartingResourcesLevel)level));
    }

    private void RefreshFactionField(SideId side)
    {
        FactionDefinition faction = _factionChoices[ShownFactionIndex(side)];
        FactionField(side).Display(faction.DisplayName, () => MatchSettingsDescriptions.Faction(MatchConfig.LoadDefaultRules(), faction, Settings.Mode is { } mode ? MatchConfig.FindMode(mode) : null));
    }
}
