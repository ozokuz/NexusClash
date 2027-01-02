using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// What the Host changes about the world, below the Environment: up to two modifiers, of which only those are offered that do something in that world and that Match mode. The second row shows once the first has one.
/// </summary>
public sealed partial class MatchSetupPanel
{
    [Export] private MatchDropdownRow _modifierRow = null!;
    [Export] private MatchDropdownRow _secondModifierRow = null!;

    /// <summary>What each row offers after "None".</summary>
    private readonly WorldModifier[][] _offered = [[], []];

    public MatchDropdownRow ModifierRow => _modifierRow;
    public MatchDropdownRow SecondModifierRow => _secondModifierRow;

    private void ConnectModifiers()
    {
        _modifierRow.ItemChosen += index => OnModifierChosen(0, index);
        _secondModifierRow.ItemChosen += index => OnModifierChosen(1, index);
    }

    private void RefreshModifierRows()
    {
        IReadOnlyList<WorldModifier> all = MatchConfig.OfferedModifiers(Settings.Environment, Settings.Mode);
        ValueList<WorldModifier> chosen = Settings.PlayedModifiers;
        ShowModifiers(0, _modifierRow, all, chosen);
        ShowModifiers(1, _secondModifierRow, [.. all.Where(modifier => chosen.Count > 0 && modifier.Kind != chosen[0].Kind)], chosen);
        _modifierRow.Visible = all.Count > 0;
        _secondModifierRow.Visible = chosen.Count > 0 && _offered[1].Length > 0;
    }

    private void ShowModifiers(int place, MatchDropdownRow row, IReadOnlyList<WorldModifier> offered, ValueList<WorldModifier> chosen)
    {
        if (!_offered[place].SequenceEqual(offered) || row.SelectedIndex < 0)
        {
            _offered[place] = [.. offered];
            row.SetItems(["None", .. offered.Select(MatchConfig.GetModifierDisplayName)]);
            row.SetDescriptions(index => MatchSettingsDescriptions.Modifier(index == 0 ? null : _offered[place][index - 1]));
        }

        row.Select(place < chosen.Count ? Array.IndexOf(_offered[place], chosen[place]) + 1 : 0);
    }

    private void OnModifierChosen(int place, int index) => Choose(Settings.WithModifier(place, index == 0 ? null : _offered[place][index - 1]));
}
