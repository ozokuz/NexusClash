using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// The Match settings only some Match modes have, shown as the chosen mode's data says (<see cref="MatchModeDefinition.OwnSettings"/>): when the Closing Bell
/// rings, the opening Credits, and whether there are Claims and Traders. What the mode has by itself is always one of the choices.
/// </summary>
public sealed partial class MatchSetupPanel
{
    [Export] private MatchDropdownRow _lengthRow = null!;
    [Export] private MatchDropdownRow _creditsRow = null!;
    [Export] private MatchToggleRow _claimsRow = null!;
    [Export] private MatchToggleRow _tradersRow = null!;

    private int[] _lengthChoices = [];
    private int[] _creditChoices = [];

    public MatchDropdownRow LengthRow => _lengthRow;
    public MatchDropdownRow CreditsRow => _creditsRow;
    public MatchToggleRow ClaimsRow => _claimsRow;
    public MatchToggleRow TradersRow => _tradersRow;

    /// <summary>The chosen mode when it has an economy the Host can change.</summary>
    private static EconomyDefinition? EconomyOf(MatchModeDefinition? mode) => mode?.OwnSettings == null ? null : mode.Economy;

    private void RefreshEconomyRows()
    {
        MatchModeDefinition? mode = MatchConfig.FindMode(Settings.Mode);
        _startingResourcesRow.Visible = mode is not { HidesStartingResources: true };
        EconomyDefinition? economy = EconomyOf(mode);
        ModeSettingsDefinition? own = economy == null ? null : mode!.OwnSettings;
        _lengthRow.Visible = economy?.Buyouts != null && own!.LengthMinutes.Length > 0;
        _creditsRow.Visible = own is { OpeningCredits.Length: > 0 };
        _claimsRow.Visible = own is { ClaimsCanBeOff: true };
        _tradersRow.Visible = own is { TradersCanBeOff: true };
        if (_lengthRow.Visible)
        {
            _lengthChoices = Show(_lengthRow, own!.LengthMinutes.Select(minutes => minutes * 60), economy!.Buyouts!.ClosingBellSeconds, Settings.Economy.LengthSeconds, MatchSettingsDescriptions.LengthName, MatchSettingsDescriptions.Length);
        }

        if (_creditsRow.Visible)
        {
            _creditChoices = Show(_creditsRow, own!.OpeningCredits, economy!.OpeningCredits, Settings.Economy.OpeningCredits, MatchSettingsDescriptions.CreditsName, MatchSettingsDescriptions.OpeningCredits);
        }

        _claimsRow.Display(Settings.Economy.HasClaims);
        _tradersRow.Display(Settings.Economy.HasTraders);
    }

    /// <summary>Lists <paramref name="offered"/> with the mode's <paramref name="usual"/> number and the <paramref name="chosen"/> one, and selects the one that counts.</summary>
    private static int[] Show(MatchDropdownRow row, IEnumerable<int> offered, int usual, int? chosen, Func<int, string> name, Func<int, Kit.TooltipContent> describe)
    {
        int[] choices = [.. offered.Append(usual).Append(chosen ?? usual).Distinct().Order()];
        string[] names = [.. choices.Select(choice => choice == usual ? $"{name(choice)} (standard)" : name(choice))];
        if (!names.SequenceEqual(row.ItemNames))
        {
            row.SetItems(names);
            row.SetDescriptions(index => describe(choices[index]));
        }

        row.Select(Array.IndexOf(choices, chosen ?? usual));
        return choices;
    }

    /// <summary>Null for the mode's own number, so that the choice follows the mode when that changes.</summary>
    private static int? Unless(int usual, int choice) => choice == usual ? null : choice;

    private void OnLengthChosen(int index) =>
        ChooseEconomy(Settings.Economy with { LengthSeconds = Unless(MatchConfig.FindMode(Settings.Mode)!.Economy!.Buyouts!.ClosingBellSeconds, _lengthChoices[index]) });

    private void OnCreditsChosen(int index) =>
        ChooseEconomy(Settings.Economy with { OpeningCredits = Unless(MatchConfig.FindMode(Settings.Mode)!.Economy!.OpeningCredits, _creditChoices[index]) });

    private void OnClaimsChosen(bool on) => ChooseEconomy(Settings.Economy with { HasClaims = on });

    private void OnTradersChosen(bool on) => ChooseEconomy(Settings.Economy with { HasTraders = on });

    private void ChooseEconomy(EconomySettings economy) => Choose(Settings with { Economy = economy });

    private void SetEconomyReadOnly(bool readOnly)
    {
        foreach (MatchDropdownRow row in new[] { _lengthRow, _creditsRow })
        {
            row.SetReadOnly(readOnly);
            row.ClearHighlight();
        }

        foreach (MatchToggleRow row in new[] { _claimsRow, _tradersRow })
        {
            row.SetReadOnly(readOnly);
            row.ClearHighlight();
        }
    }

    private void HighlightEconomyChanges(EconomySettings previous, EconomySettings received)
    {
        if (previous.LengthSeconds != received.LengthSeconds)
        {
            _lengthRow.Highlight();
        }

        if (previous.OpeningCredits != received.OpeningCredits)
        {
            _creditsRow.Highlight();
        }

        if (previous.HasClaims != received.HasClaims)
        {
            _claimsRow.Highlight();
        }

        if (previous.HasTraders != received.HasTraders)
        {
            _tradersRow.Highlight();
        }
    }
}
