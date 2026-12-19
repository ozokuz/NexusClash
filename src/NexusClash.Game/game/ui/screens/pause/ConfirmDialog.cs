using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Pause;

/// <summary>
/// The confirmation shown before an action that loses a match or drops a connected player, authored in
/// confirm_dialog.tscn: Restart, Quit to title, Leave match and Surrender over the pause menu, and
/// leaving LAN Match setup. Its buttons are raised as <see cref="CancelRequested"/> and
/// <see cref="ConfirmRequested"/>; the owner decides what is being confirmed.
/// </summary>
public sealed partial class ConfirmDialog : Panel
{
    [Signal]
    public delegate void CancelRequestedEventHandler();

    [Signal]
    public delegate void ConfirmRequestedEventHandler();

    [Export] private UiPanel card = null!;
    [Export] private Label heading = null!;
    [Export] private Label detail = null!;
    [Export] private UiButton cancelButton = null!;
    [Export] private UiButton actionButton = null!;

    public Control Root => this;
    public UiPanel Card => card;
    public Label Heading => heading;
    public Label Detail => detail;
    public UiButton CancelButton => cancelButton;
    public UiButton ActionButton => actionButton;

    /// <summary>
    /// Shows the dialog for <paramref name="action"/>. In a LAN match Quit to title counts as a
    /// Surrender, and the wording says so.
    /// </summary>
    public void Open(MatchFlowConfirm action, bool isLan)
    {
        (string title, string body, string verb) = action switch
        {
            MatchFlowConfirm.Restart => ("Restart match?", "This match will be lost.", "Restart"),
            MatchFlowConfirm.Surrender => ("Surrender?", "Your side is defeated and the other side wins.", "Surrender"),
            _ when isLan => ("Leave match?", "Leaving counts as a Surrender. The other side wins.", "Leave"),
            _ => ("Quit to title?", "This match will be lost.", "Quit"),
        };
        Open(title, body, verb);
    }

    /// <summary>Shows the dialog with <paramref name="title"/>, <paramref name="body"/> and the confirm button's <paramref name="verb"/>.</summary>
    public void Open(string title, string body, string verb)
    {
        heading.Text = title;
        detail.Text = body;
        actionButton.Text = verb;
        Visible = true;
    }

    /// <summary>The Host confirms an action that ends the session for a connected Guest.</summary>
    public void OpenSendingGuestToTitle(string title, string verb) =>
        Open(title, "The Guest will be sent back to the title menu.", verb);

    /// <summary>The Guest confirms leaving the Host's session.</summary>
    public void OpenLeavingAsGuest(string title, string verb) =>
        Open(title, "You will return to the title menu.", verb);

    public void OnCancelPressed() => EmitSignal(SignalName.CancelRequested);

    public void OnConfirmPressed() => EmitSignal(SignalName.ConfirmRequested);
}
