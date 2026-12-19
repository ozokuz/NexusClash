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

    [Export] private MatchDropdownRow dropdownRow = null!;
    [Export] private Control actions = null!;
    [Export] private UiButton saveAsButton = null!;
    [Export] private UiButton renameButton = null!;
    [Export] private UiButton deleteButton = null!;

    private string[] shownNames = [];
    private string[] disabledReasons = [];

    /// <summary>Raised with a preset's name when the player picks it from the dropdown.</summary>
    public event Action<string>? PresetChosen;

    public event Action? SaveAsRequested;
    public event Action? RenameRequested;
    public event Action? DeleteRequested;

    public MatchDropdownRow DropdownRow => dropdownRow;
    public UiButton SaveAsButton => saveAsButton;
    public UiButton RenameButton => renameButton;
    public UiButton DeleteButton => deleteButton;
    /// <summary>The preset name the dropdown shows.</summary>
    public string SelectedName => dropdownRow.SelectedText;
    /// <summary>The names listed in the dropdown, in order.</summary>
    public IReadOnlyList<string> ItemNames => shownNames;
    public bool IsReadOnly => dropdownRow.IsReadOnly;

    public override void _Ready()
    {
        dropdownRow.OptionName = OptionName;
        dropdownRow.NameLabel.Text = OptionName;
        dropdownRow.ItemChosen += OnItemChosen;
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

        shownNames = [.. items];
        disabledReasons = [.. shownNames.Select(name => disabledReason?.Invoke(name) ?? string.Empty)];
        dropdownRow.SetItems(shownNames);
        for (int i = 0; i < disabledReasons.Length; i++)
        {
            dropdownRow.SetItemDisabled(i, disabledReasons[i]);
        }

        dropdownRow.Select(index);
        renameButton.Interactable = canEdit;
        deleteButton.Interactable = canEdit;
    }

    /// <summary>Why the preset <paramref name="name"/> can't be picked now; empty when it can or isn't listed.</summary>
    public string DisabledReason(string name)
    {
        int index = Array.IndexOf(shownNames, name);
        return index >= 0 ? disabledReasons[index] : string.Empty;
    }

    /// <summary>Picks the preset <paramref name="name"/> as a player would from the open dropdown.</summary>
    public void Pick(string name) => dropdownRow.Pick(Array.IndexOf(shownNames, name));

    /// <summary>The Guest's view: the dropdown can't be opened and the buttons are hidden.</summary>
    public void SetReadOnly(bool readOnly)
    {
        dropdownRow.SetReadOnly(readOnly);
        actions.Visible = !readOnly;
    }

    public void Highlight() => dropdownRow.Highlight();
    public void ClearHighlight() => dropdownRow.ClearHighlight();

    private void OnItemChosen(int index)
    {
        if (index >= 0 && index < shownNames.Length && disabledReasons[index].Length == 0)
        {
            PresetChosen?.Invoke(shownNames[index]);
        }
    }
}
