using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Result;

/// <summary>
/// The "Match Interrupted" screen shown when a LAN match loses its connection, authored in
/// interrupted_screen.tscn. Its button is raised as <see cref="ReturnToTitleRequested"/>.
/// </summary>
public sealed partial class InterruptedScreen : Panel
{
    public const string DefaultReason = "Connection to the other player was lost.";

    [Signal]
    public delegate void ReturnToTitleRequestedEventHandler();

    [Export] private UiPanel card = null!;
    [Export] private Label heading = null!;
    [Export] private Label detail = null!;
    [Export] private Label summary = null!;
    [Export] private UiButton returnButton = null!;

    public Control Root => this;
    public UiPanel Card => card;
    public Label Heading => heading;
    public Label Detail => detail;
    public Label Summary => summary;
    public UiButton ReturnButton => returnButton;

    /// <summary>Fills in why the match stopped (the default reason when none is known) and the summary line.</summary>
    public void ShowReason(string? reason, string summaryText)
    {
        detail.Text = string.IsNullOrEmpty(reason) ? DefaultReason : reason;
        summary.Text = summaryText;
    }

    public void OnReturnPressed() => EmitSignal(SignalName.ReturnToTitleRequested);
}
