using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// One Match setup row with an on/off toggle, authored in match_toggle_row.tscn, styled like the
/// Fullscreen toggle in Settings. A read-only row (the Guest's view) ignores clicks;
/// <see cref="Highlight"/> briefly tints the row so the Guest notices a change by the Host.
/// </summary>
public sealed partial class MatchToggleRow : HBoxContainer
{
    [Signal]
    public delegate void ToggleChosenEventHandler(bool on);

    [Export] public string OptionName { get; set; } = string.Empty;

    [Export] private Label _nameLabel = null!;
    [Export] private UiButton _toggle = null!;
    [Export] private Panel _knob = null!;

    private readonly RowHighlight _highlight = new();

    public Label NameLabel => _nameLabel;
    public UiButton Toggle => _toggle;
    public bool IsOn { get; private set; }
    public bool IsReadOnly { get; private set; }
    public bool IsHighlighted => _highlight.IsActive;

    public override void _Ready()
    {
        _nameLabel.Text = OptionName;
        Display(IsOn);
    }

    public override void _Process(double delta) => _highlight.Process(this, delta);

    /// <summary>Shows <paramref name="on"/> without raising <see cref="ToggleChosen"/>.</summary>
    public void Display(bool on)
    {
        IsOn = on;
        _toggle.ThemeTypeVariation = on ? UiStyles.ToggleOnButton : UiStyles.ToggleButton;
        _knob.ThemeTypeVariation = IsReadOnly ? UiStyles.ToggleKnobDisabled : on ? UiStyles.ToggleKnobOn : UiStyles.ToggleKnob;
        _knob.Position = new Vector2(on ? 24f : 4f, 4f);
    }

    /// <summary>Makes the row read-only: the toggle is disabled and clicks change nothing.</summary>
    public void SetReadOnly(bool readOnly)
    {
        IsReadOnly = readOnly;
        _toggle.Interactable = !readOnly;
        Display(IsOn);
    }

    public void SetDescription(TooltipContent description)
    {
        UiKit.AddTooltip(_toggle, description);
    }

    /// <summary>Briefly tints the row to draw attention to a change made elsewhere.</summary>
    public void Highlight() => _highlight.Start(this);

    /// <summary>Ends any running <see cref="Highlight"/> at once.</summary>
    public void ClearHighlight() => _highlight.Clear(this);

    private void OnTogglePressed()
    {
        if (IsReadOnly)
        {
            return;
        }

        Display(!IsOn);
        EmitSignal(SignalName.ToggleChosen, IsOn);
    }
}
