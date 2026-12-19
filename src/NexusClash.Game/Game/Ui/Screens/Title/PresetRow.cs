using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// A preset picker in Match setup, authored in preset_row.tscn: a dropdown of the saved Map presets
/// or Match presets, showing "Custom (unsaved)" once the settings no longer match one, and the Save
/// as…, Rename… and Delete buttons. Rename and Delete only work on the Host's own presets. The
/// Guest's read-only view shows just the Host's preset name.
/// </summary>
public sealed partial class PresetRow : VBoxContainer
{
    /// <summary>The row's name, such as "Map preset".</summary>
    [Export] public string OptionName { get; set; } = string.Empty;

    [Export] private MatchDropdownRow _dropdownRow = null!;
    [Export] private Control _actions = null!;
    [Export] private UiButton _saveAsButton = null!;
    [Export] private UiButton _renameButton = null!;
    [Export] private UiButton _deleteButton = null!;

    private string[] _shownNames = [];
    private string[] _disabledReasons = [];

    /// <summary>Raised with a preset's name when the player picks it from the dropdown.</summary>
    public event Action<string>? PresetChosen;

    public event Action? SaveAsRequested;
    public event Action? RenameRequested;
    public event Action? DeleteRequested;

    public MatchDropdownRow DropdownRow => _dropdownRow;
    public UiButton SaveAsButton => _saveAsButton;
    public UiButton RenameButton => _renameButton;
    public UiButton DeleteButton => _deleteButton;
    /// <summary>The preset name the dropdown shows.</summary>
    public string SelectedName => _dropdownRow.SelectedText;
    /// <summary>The names listed in the dropdown, in order.</summary>
    public IReadOnlyList<string> ItemNames => _shownNames;
    public bool IsReadOnly => _dropdownRow.IsReadOnly;

    public override void _Ready()
    {
        _dropdownRow.OptionName = OptionName;
        _dropdownRow.NameLabel.Text = OptionName;
        _dropdownRow.ItemChosen += OnItemChosen;
    }

    public void OnSaveAsPressed() => SaveAsRequested?.Invoke();
    public void OnRenamePressed() => RenameRequested?.Invoke();
    public void OnDeletePressed() => DeleteRequested?.Invoke();

    /// <summary>
    /// Lists <paramref name="names"/> and shows <paramref name="selected"/>, adding it at the end
    /// when it isn't listed (such as "Custom (unsaved)"). <paramref name="canEdit"/> enables Rename and Delete.
    /// <paramref name="disabledReason"/> gives why a preset can't be picked now, or an empty string
    /// when it can; a disabled preset shows the reason as its tooltip and picking it does nothing.
    /// </summary>
    public void Display(IReadOnlyList<string> names, string selected, bool canEdit, Func<string, string>? disabledReason = null)
    {
        ArgumentNullException.ThrowIfNull(names);
        List<string> items = [.. names];
        int index = items.IndexOf(selected);
        if (index < 0)
        {
            items.Add(selected);
            index = items.Count - 1;
        }

        _shownNames = [.. items];
        _disabledReasons = [.. _shownNames.Select(name => disabledReason?.Invoke(name) ?? string.Empty)];
        _dropdownRow.SetItems(_shownNames);
        for (int i = 0; i < _disabledReasons.Length; i++)
        {
            _dropdownRow.SetItemDisabled(i, _disabledReasons[i]);
        }

        _dropdownRow.Select(index);
        _renameButton.Interactable = canEdit;
        _deleteButton.Interactable = canEdit;
    }

    /// <summary>Why the preset <paramref name="name"/> can't be picked now; empty when it can or isn't listed.</summary>
    public string DisabledReason(string name)
    {
        int index = Array.IndexOf(_shownNames, name);
        return index >= 0 ? _disabledReasons[index] : string.Empty;
    }

    /// <summary>Picks the preset <paramref name="name"/> as a player would from the open dropdown.</summary>
    public void Pick(string name) => _dropdownRow.Pick(Array.IndexOf(_shownNames, name));

    /// <summary>The Guest's view: the dropdown can't be opened and the buttons are hidden.</summary>
    public void SetReadOnly(bool readOnly)
    {
        _dropdownRow.SetReadOnly(readOnly);
        _actions.Visible = !readOnly;
    }

    public void Highlight() => _dropdownRow.Highlight();
    public void ClearHighlight() => _dropdownRow.ClearHighlight();

    private void OnItemChosen(int index)
    {
        if (index >= 0 && index < _shownNames.Length && _disabledReasons[index].Length == 0)
        {
            PresetChosen?.Invoke(_shownNames[index]);
        }
    }
}
