using System;
using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// The Faction beside a Seat in Match setup, authored in faction_field.tscn: a button with the name
/// of the Seat's Faction that opens the <see cref="FactionPickerView"/>. A read-only field (the
/// Guest's view) can't be pressed; <see cref="Highlight"/> briefly tints it so the Guest notices a
/// change made by the Host.
/// </summary>
public sealed partial class FactionField : Button
{
    private readonly RowHighlight _highlight = new();

    public string SelectedText => Text;
    public bool IsReadOnly => Disabled;
    public bool IsHighlighted => _highlight.IsActive;

    // It looks like the dropdowns around it, so it takes their arrow as well.
    public override void _Ready() => Icon = GetThemeIcon("arrow", "OptionButton");

    public override void _Process(double delta) => _highlight.Process(this, delta);

    /// <summary>Shows <paramref name="faction"/> as the Seat's Faction, with <paramref name="describe"/> as its tooltip.</summary>
    public void Display(string faction, Func<TooltipContent> describe)
    {
        Text = faction;
        UiKit.AddTooltip(this, describe);
    }

    public void SetReadOnly(bool readOnly) => Disabled = readOnly;

    /// <summary>Briefly tints the field to draw attention to a change made elsewhere.</summary>
    public void Highlight() => _highlight.Start(this);

    /// <summary>Ends any running <see cref="Highlight"/> at once.</summary>
    public void ClearHighlight() => _highlight.Clear(this);
}
