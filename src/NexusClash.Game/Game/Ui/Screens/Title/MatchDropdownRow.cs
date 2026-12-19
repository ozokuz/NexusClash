using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// One Match setup row with a dropdown, authored in match_dropdown_row.tscn: the setting's name and
/// an <see cref="OptionButton"/> listing <see cref="ItemNames"/> in order, so item index i is level i.
/// A read-only row (the Guest's view) can't be opened; <see cref="Highlight"/> briefly tints the
/// row so the Guest notices a change made by the Host.
/// </summary>
public sealed partial class MatchDropdownRow : HBoxContainer
{
    [Signal]
    public delegate void ItemChosenEventHandler(int index);

    [Export] public string OptionName { get; set; } = string.Empty;
    [Export] public string[] ItemNames { get; set; } = [];

    [Export] private Label nameLabel = null!;
    [Export] private OptionButton dropdown = null!;

    private readonly RowHighlight highlight = new();
    private Func<int, TooltipContent>? describe;
    private bool populated;

    public Label NameLabel => nameLabel;
    public OptionButton Dropdown => dropdown;
    public int SelectedIndex => dropdown.Selected;
    public string SelectedText => dropdown.Selected >= 0 ? dropdown.GetItemText(dropdown.Selected) : string.Empty;
    public bool IsReadOnly { get; private set; }
    public bool IsHighlighted => highlight.IsActive;

    public override void _Ready()
    {
        Populate();
    }

    public override void _Process(double delta) => highlight.Process(this, delta);

    /// <summary>Shows <paramref name="index"/> without raising <see cref="ItemChosen"/>.</summary>
    public void Select(int index)
    {
        Populate();
        dropdown.Select(Math.Clamp(index, 0, Math.Max(0, dropdown.ItemCount - 1)));
    }

    /// <summary>Replaces the items with <paramref name="names"/>, in order, without raising <see cref="ItemChosen"/>.</summary>
    public void SetItems(IReadOnlyList<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        ItemNames = [.. names];
        populated = false;
        Populate();
    }

    /// <summary>Picks <paramref name="index"/> as a player would from the open list; ignored when read-only.</summary>
    public void Pick(int index)
    {
        if (IsReadOnly)
        {
            return;
        }

        Select(index);
        dropdown.EmitSignal(OptionButton.SignalName.ItemSelected, (long)dropdown.Selected);
    }

    /// <summary>Makes the row read-only: the dropdown is disabled and picks change nothing.</summary>
    public void SetReadOnly(bool readOnly)
    {
        IsReadOnly = readOnly;
        dropdown.Disabled = readOnly;
    }

    /// <summary>
    /// Disables item <paramref name="index"/> with <paramref name="reason"/> as its tooltip in the
    /// list, or enables it again when <paramref name="reason"/> is empty.
    /// </summary>
    public void SetItemDisabled(int index, string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        Populate();
        dropdown.SetItemDisabled(index, reason.Length > 0);
        dropdown.GetPopup().SetItemTooltip(index, reason);
    }

    /// <summary>Describes each item: its tooltip in the list, and the dropdown's tooltip while it is selected.</summary>
    public void SetDescriptions(Func<int, TooltipContent> description)
    {
        Populate();
        bool first = describe == null;
        describe = description;
        PopupMenu popup = dropdown.GetPopup();
        for (int i = 0; i < dropdown.ItemCount; i++)
        {
            popup.SetItemTooltip(i, description(i).Body);
        }

        if (first)
        {
            UiKit.AddTooltip(dropdown, () => describe!(Math.Max(0, dropdown.Selected)));
        }
    }

    /// <summary>Briefly tints the row to draw attention to a change made elsewhere.</summary>
    public void Highlight() => highlight.Start(this);

    /// <summary>Ends any running <see cref="Highlight"/> at once.</summary>
    public void ClearHighlight() => highlight.Clear(this);

    private void Populate()
    {
        if (populated)
        {
            return;
        }

        populated = true;
        nameLabel.Text = OptionName;
        dropdown.Clear();
        foreach (string item in ItemNames)
        {
            dropdown.AddItem(item);
        }

        dropdown.GetPopup().ThemeTypeVariation = UiStyles.SettingsDropdownPopup;
        if (dropdown.ItemCount > 0)
        {
            dropdown.Select(0);
        }
    }

    private void OnItemSelected(long index)
    {
        if (IsReadOnly)
        {
            return;
        }

        EmitSignal(SignalName.ItemChosen, (int)index);
    }
}
