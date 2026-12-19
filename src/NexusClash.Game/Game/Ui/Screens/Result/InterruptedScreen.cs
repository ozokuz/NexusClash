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

    [Export] private UiPanel _card = null!;
    [Export] private Label _heading = null!;
    [Export] private Label _detail = null!;
    [Export] private Label _summary = null!;
    [Export] private UiButton _returnButton = null!;

    public Control Root => this;
    public UiPanel Card => _card;
    public Label Heading => _heading;
    public Label Detail => _detail;
    public Label Summary => _summary;
    public UiButton ReturnButton => _returnButton;

    /// <summary>Fills in why the match stopped (the default reason when none is known) and the summary line.</summary>
    public void ShowReason(string? reason, string summaryText)
    {
        _detail.Text = string.IsNullOrEmpty(reason) ? DefaultReason : reason;
        _summary.Text = summaryText;
    }

    public void OnReturnPressed() => EmitSignal(SignalName.ReturnToTitleRequested);
}
