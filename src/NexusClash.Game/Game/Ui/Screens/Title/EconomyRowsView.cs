using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// The Match settings only some Match modes have, shown as the chosen mode's data says (<see cref="MatchModeDefinition.OwnSettings"/>): when the Closing Bell
/// rings, the opening Credits, and whether there are Claims, Traders, Schemes, Patents and shocks, and how often Map events come. What the mode has by itself is always one of the choices. Authored in economy_rows.tscn.
/// </summary>
public sealed partial class EconomyRowsView : VBoxContainer
{
    [Export] private MatchDropdownRow _lengthRow = null!;
    [Export] private MatchDropdownRow _creditsRow = null!;
    [Export] private MatchToggleRow _claimsRow = null!;
    [Export] private MatchToggleRow _tradersRow = null!;
    [Export] private MatchToggleRow _schemesRow = null!;
    [Export] private MatchToggleRow _patentsRow = null!;
    [Export] private MatchToggleRow _shocksRow = null!;
    [Export] private MapEventsRow _eventsRow = null!;

    private EconomyDefinition? _economy;
    private EconomySettings _settings = null!;
    private int[] _lengthChoices = [];
    private int[] _creditChoices = [];

    /// <summary>Raised with the settings as the player changed them.</summary>
    public event Action<EconomySettings>? SettingsChosen;

    public MatchDropdownRow LengthRow => _lengthRow;
    public MatchDropdownRow CreditsRow => _creditsRow;
    public MatchToggleRow ClaimsRow => _claimsRow;
    public MatchToggleRow TradersRow => _tradersRow;
    public MatchToggleRow SchemesRow => _schemesRow;
    public MatchToggleRow PatentsRow => _patentsRow;
    public MatchToggleRow ShocksRow => _shocksRow;
    public MapEventsRow EventsRow => _eventsRow;

    public override void _Ready()
    {
        _claimsRow.SetDescription(MatchSettingsDescriptions.Claims);
        _tradersRow.SetDescription(MatchSettingsDescriptions.Traders);
        _schemesRow.SetDescription(MatchSettingsDescriptions.Schemes);
        _patentsRow.SetDescription(MatchSettingsDescriptions.Patents);
        _shocksRow.SetDescription(MatchSettingsDescriptions.Shocks);
    }

    private MatchToggleRow[] ToggleRows => [_claimsRow, _tradersRow, _schemesRow, _patentsRow, _shocksRow];

    /// <summary>The chosen mode when it has an economy the Host can change.</summary>
    private static EconomyDefinition? EconomyOf(MatchModeDefinition? mode) => mode?.OwnSettings == null ? null : mode.Economy;

    /// <summary>Shows <paramref name="settings"/> in the rows <paramref name="mode"/> has; hidden when it has none.</summary>
    public void Refresh(MatchModeDefinition? mode, EconomySettings settings)
    {
        EconomyDefinition? economy = EconomyOf(mode);
        _economy = economy;
        _settings = settings;
        ModeSettingsDefinition? own = economy == null ? null : mode!.OwnSettings;
        _lengthRow.Visible = economy?.Buyouts != null && own!.LengthMinutes.Length > 0;
        _creditsRow.Visible = own is { OpeningCredits.Length: > 0 };
        _claimsRow.Visible = own is { ClaimsCanBeOff: true };
        _tradersRow.Visible = own is { TradersCanBeOff: true };
        _schemesRow.Visible = own is { SchemesCanBeOff: true };
        _patentsRow.Visible = own is { PatentsCanBeOff: true };
        _shocksRow.Visible = own is { ShocksCanBeOff: true };
        _eventsRow.Visible = mode is { Events: not null, OwnSettings: null or { EventsCanChange: true } }; // A mode without a Market has them too.
        Visible = _lengthRow.Visible || _creditsRow.Visible || _eventsRow.Visible || ToggleRows.Any(row => row.Visible);
        if (_lengthRow.Visible)
        {
            _lengthChoices = Show(_lengthRow, own!.LengthMinutes.Select(minutes => minutes * 60), economy!.Buyouts!.ClosingBellSeconds, settings.LengthSeconds, MatchSettingsDescriptions.LengthName, MatchSettingsDescriptions.Length);
        }

        if (_creditsRow.Visible)
        {
            _creditChoices = Show(_creditsRow, own!.OpeningCredits, economy!.OpeningCredits, settings.OpeningCredits, MatchSettingsDescriptions.CreditsName, MatchSettingsDescriptions.OpeningCredits);
        }

        _claimsRow.Display(settings.HasClaims);
        _tradersRow.Display(settings.HasTraders);
        _schemesRow.Display(settings.HasSchemes);
        _patentsRow.Display(settings.HasPatents);
        _shocksRow.Display(settings.HasShocks);
        _eventsRow.Display(settings.Events);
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
        SettingsChosen?.Invoke(_settings with { LengthSeconds = Unless(_economy!.Buyouts!.ClosingBellSeconds, _lengthChoices[index]) });

    private void OnCreditsChosen(int index) =>
        SettingsChosen?.Invoke(_settings with { OpeningCredits = Unless(_economy!.OpeningCredits, _creditChoices[index]) });

    private void OnClaimsChosen(bool on) => SettingsChosen?.Invoke(_settings with { HasClaims = on });

    private void OnTradersChosen(bool on) => SettingsChosen?.Invoke(_settings with { HasTraders = on });

    private void OnSchemesChosen(bool on) => SettingsChosen?.Invoke(_settings with { HasSchemes = on });

    private void OnPatentsChosen(bool on) => SettingsChosen?.Invoke(_settings with { HasPatents = on });

    private void OnShocksChosen(bool on) => SettingsChosen?.Invoke(_settings with { HasShocks = on });

    public void SetReadOnly(bool readOnly)
    {
        _eventsRow.ClearHighlight();
        foreach (MatchDropdownRow row in new[] { _lengthRow, _creditsRow })
        {
            row.SetReadOnly(readOnly);
            row.ClearHighlight();
        }

        foreach (MatchToggleRow row in ToggleRows)
        {
            row.SetReadOnly(readOnly);
            row.ClearHighlight();
        }
    }

    /// <summary>Marks the rows in which what the Host sent differs.</summary>
    public void HighlightChanges(EconomySettings previous, EconomySettings received)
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

        if (previous.HasSchemes != received.HasSchemes)
        {
            _schemesRow.Highlight();
        }

        if (previous.HasPatents != received.HasPatents)
        {
            _patentsRow.Highlight();
        }

        if (previous.HasShocks != received.HasShocks)
        {
            _shocksRow.Highlight();
        }

        if (previous.Events != received.Events)
        {
            _eventsRow.Highlight();
        }
    }
}
