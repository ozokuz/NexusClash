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

    [Export] private Label _nameLabel = null!;
    [Export] private OptionButton _dropdown = null!;

    private readonly RowHighlight _highlight = new();
    private Func<int, TooltipContent>? _describe;
    private bool _populated;

    public Label NameLabel => _nameLabel;
    public OptionButton Dropdown => _dropdown;
    public int SelectedIndex => _dropdown.Selected;
    public string SelectedText => _dropdown.Selected >= 0 ? _dropdown.GetItemText(_dropdown.Selected) : string.Empty;
    public bool IsReadOnly { get; private set; }
    public bool IsHighlighted => _highlight.IsActive;

    public override void _Ready()
    {
        Populate();
    }

    public override void _Process(double delta) => _highlight.Process(this, delta);

    /// <summary>Shows <paramref name="index"/> without raising <see cref="ItemChosen"/>.</summary>
    public void Select(int index)
    {
        Populate();
        _dropdown.Select(Math.Clamp(index, 0, Math.Max(0, _dropdown.ItemCount - 1)));
    }

    /// <summary>Renames the row, for a setting named after what the match rules list.</summary>
    public void SetOptionName(string name)
    {
        OptionName = name;
        _nameLabel.Text = name;
    }

    /// <summary>Replaces the items with <paramref name="names"/>, in order, without raising <see cref="ItemChosen"/>.</summary>
    public void SetItems(IReadOnlyList<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        ItemNames = [.. names];
        _populated = false;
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
        _dropdown.EmitSignal(OptionButton.SignalName.ItemSelected, (long)_dropdown.Selected);
    }

    /// <summary>Makes the row read-only: the dropdown is disabled and picks change nothing.</summary>
    public void SetReadOnly(bool readOnly)
    {
        IsReadOnly = readOnly;
        _dropdown.Disabled = readOnly;
    }

    /// <summary>
    /// Disables item <paramref name="index"/> with <paramref name="reason"/> as its tooltip in the
    /// list, or enables it again when <paramref name="reason"/> is empty.
    /// </summary>
    public void SetItemDisabled(int index, string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        Populate();
        _dropdown.SetItemDisabled(index, reason.Length > 0);
        _dropdown.GetPopup().SetItemTooltip(index, reason);
    }

    /// <summary>Describes each item: its tooltip in the list, and the dropdown's tooltip while it is selected.</summary>
    public void SetDescriptions(Func<int, TooltipContent> description)
    {
        Populate();
        bool first = _describe == null;
        _describe = description;
        PopupMenu popup = _dropdown.GetPopup();
        for (int i = 0; i < _dropdown.ItemCount; i++)
        {
            popup.SetItemTooltip(i, description(i).Body);
        }

        if (first)
        {
            UiKit.AddTooltip(_dropdown, () => _describe!(Math.Max(0, _dropdown.Selected)));
        }
    }

    /// <summary>Briefly tints the row to draw attention to a change made elsewhere.</summary>
    public void Highlight() => _highlight.Start(this);

    /// <summary>Ends any running <see cref="Highlight"/> at once.</summary>
    public void ClearHighlight() => _highlight.Clear(this);

    private void Populate()
    {
        if (_populated)
        {
            return;
        }

        _populated = true;
        _nameLabel.Text = OptionName;
        _dropdown.Clear();
        foreach (string item in ItemNames)
        {
            _dropdown.AddItem(item);
        }

        _dropdown.GetPopup().ThemeTypeVariation = UiStyles.SettingsDropdownPopup;
        if (_dropdown.ItemCount > 0)
        {
            _dropdown.Select(0);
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
