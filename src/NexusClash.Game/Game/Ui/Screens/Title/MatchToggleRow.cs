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

    [Export] private Label nameLabel = null!;
    [Export] private UiButton toggle = null!;
    [Export] private Panel knob = null!;

    private readonly RowHighlight highlight = new();

    public Label NameLabel => nameLabel;
    public UiButton Toggle => toggle;
    public bool IsOn { get; private set; }
    public bool IsReadOnly { get; private set; }
    public bool IsHighlighted => highlight.IsActive;

    public override void _Ready()
    {
        nameLabel.Text = OptionName;
        Display(IsOn);
    }

    public override void _Process(double delta) => highlight.Process(this, delta);

    /// <summary>Shows <paramref name="on"/> without raising <see cref="ToggleChosen"/>.</summary>
    public void Display(bool on)
    {
        IsOn = on;
        toggle.ThemeTypeVariation = on ? UiStyles.ToggleOnButton : UiStyles.ToggleButton;
        knob.Position = new Vector2(on ? 24f : 4f, 4f);
    }

    /// <summary>Makes the row read-only: the toggle is disabled and clicks change nothing.</summary>
    public void SetReadOnly(bool readOnly)
    {
        IsReadOnly = readOnly;
        toggle.Interactable = !readOnly;
    }

    public void SetDescription(TooltipContent description)
    {
        UiKit.AddTooltip(toggle, description);
    }

    /// <summary>Briefly tints the row to draw attention to a change made elsewhere.</summary>
    public void Highlight() => highlight.Start(this);

    /// <summary>Ends any running <see cref="Highlight"/> at once.</summary>
    public void ClearHighlight() => highlight.Clear(this);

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
