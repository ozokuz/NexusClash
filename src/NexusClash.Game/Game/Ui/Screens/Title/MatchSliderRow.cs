using System;
using System.Globalization;
using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// One Match setup row with a slider, authored in match_slider_row.tscn. The slider snaps to whole
/// steps of <see cref="Step"/> between <see cref="MinValue"/> and <see cref="MaxValue"/>, and the
/// row's name shows the value, such as "Width 96 m". A read-only row (the Guest's view) can't be
/// dragged; <see cref="Highlight"/> briefly tints the row so the Guest notices a change by the Host.
/// </summary>
public sealed partial class MatchSliderRow : HBoxContainer
{
    [Signal]
    public delegate void ValueChosenEventHandler(int value);

    [Export] public string OptionName { get; set; } = string.Empty;
    /// <summary>Text after the value, such as " m" or "%".</summary>
    [Export] public string ValueSuffix { get; set; } = string.Empty;
    [Export] public int MinValue { get; set; }
    [Export] public int MaxValue { get; set; } = 100;
    [Export] public int Step { get; set; } = 1;

    [Export] private Label _nameLabel = null!;
    [Export] private HSlider _slider = null!;

    private readonly RowHighlight _highlight = new();
    private bool _configured;

    public Label NameLabel => _nameLabel;
    public HSlider Slider => _slider;
    public int Value => (int)Math.Round(_slider.Value);
    public bool IsReadOnly { get; private set; }
    public bool IsHighlighted => _highlight.IsActive;

    public override void _Ready()
    {
        Configure();
    }

    public override void _Process(double delta) => _highlight.Process(this, delta);

    /// <summary>Narrows or widens the slider's range, for limits that come from the match rules.</summary>
    public void SetRange(int min, int max)
    {
        MinValue = min;
        MaxValue = Math.Max(min, max);
        _configured = false;
        Configure();
    }

    /// <summary>Shows <paramref name="value"/> without raising <see cref="ValueChosen"/>.</summary>
    public void Display(int value)
    {
        Configure();
        _slider.SetValueNoSignal(value);
        RefreshLabel();
    }

    /// <summary>Makes the row read-only: the slider can't be moved and changes are ignored.</summary>
    public void SetReadOnly(bool readOnly)
    {
        IsReadOnly = readOnly;
        _slider.Editable = !readOnly;
    }

    /// <summary>Grays the row out while its setting has no effect, such as Depth on a Square Map.</summary>
    public void SetInactive(bool inactive)
    {
        _slider.Editable = !inactive && !IsReadOnly;
        _nameLabel.ThemeTypeVariation = (inactive ? UiTextStyle.BodyMuted : UiTextStyle.SettingsRow).Variation;
    }

    public void SetDescription(TooltipContent description)
    {
        UiKit.AddTooltip(_slider, description);
    }

    /// <summary>Briefly tints the row to draw attention to a change made elsewhere.</summary>
    public void Highlight() => _highlight.Start(this);

    /// <summary>Ends any running <see cref="Highlight"/> at once.</summary>
    public void ClearHighlight() => _highlight.Clear(this);

    private void Configure()
    {
        if (_configured)
        {
            return;
        }

        _configured = true;
        _slider.MinValue = MinValue;
        _slider.MaxValue = MaxValue;
        _slider.Step = Math.Max(1, Step);
        _slider.Rounded = true;
        RefreshLabel();
    }

    private void RefreshLabel()
    {
        _nameLabel.Text = $"{OptionName} {Value.ToString(CultureInfo.InvariantCulture)}{ValueSuffix}";
    }

    private void OnSliderValueChanged(double value)
    {
        RefreshLabel();
        if (IsReadOnly)
        {
            return;
        }

        EmitSignal(SignalName.ValueChosen, Value);
    }
}
