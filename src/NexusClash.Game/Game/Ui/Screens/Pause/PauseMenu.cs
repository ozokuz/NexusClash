using Godot;
using NexusClash.App;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Pause;

/// <summary>
/// The in-match pause menu authored in pause_menu.tscn: Resume, Settings, Controls, Field Guide,
/// Surrender, then Restart / Quit. In a LAN match it reads "LAN Match", hides Restart and offers
/// "Leave Match". It owns the Restart / Quit / Surrender confirmation shown in its
/// <see cref="ConfirmDialog"/> and raises the confirmed action as <see cref="RestartConfirmed"/>,
/// <see cref="QuitToTitleConfirmed"/> or <see cref="SurrenderConfirmed"/>.
/// </summary>
public sealed partial class PauseMenu : Panel
{
    [Signal]
    public delegate void ResumeRequestedEventHandler();

    [Signal]
    public delegate void SettingsRequestedEventHandler();

    [Signal]
    public delegate void ControlsRequestedEventHandler();

    [Signal]
    public delegate void FieldGuideRequestedEventHandler();

    [Signal]
    public delegate void RestartRequestedEventHandler();

    [Signal]
    public delegate void QuitRequestedEventHandler();

    [Signal]
    public delegate void SurrenderRequestedEventHandler();

    [Signal]
    public delegate void RestartConfirmedEventHandler();

    [Signal]
    public delegate void SurrenderConfirmedEventHandler();

    [Signal]
    public delegate void QuitToTitleConfirmedEventHandler();

    [Export] private UiPanel card = null!;
    [Export] private Label heading = null!;
    [Export] private Label detail = null!;
    [Export] private UiButton resumeButton = null!;
    [Export] private UiButton settingsButton = null!;
    [Export] private UiButton controlsButton = null!;
    [Export] private UiButton fieldGuideButton = null!;
    [Export] private UiButton surrenderButton = null!;
    [Export] private UiButton restartButton = null!;
    [Export] private UiButton quitButton = null!;
    [Export] private ConfirmDialog confirmDialog = null!;

    private MatchFlowConfirm pendingConfirm = MatchFlowConfirm.None;
    private bool isLanMatch;

    public Control Root => this;
    public UiPanel Card => card;
    public Label Heading => heading;
    public Label Detail => detail;
    public UiButton ResumeButton => resumeButton;
    public UiButton SettingsButton => settingsButton;
    public UiButton ControlsButton => controlsButton;
    public UiButton FieldGuideButton => fieldGuideButton;
    public UiButton SurrenderButton => surrenderButton;
    public UiButton RestartButton => restartButton;
    public UiButton QuitButton => quitButton;
    public ConfirmDialog Confirm => confirmDialog;
    public MatchFlowConfirm PendingConfirm => pendingConfirm;

    /// <summary>Words the menu for a Solo or LAN match; a Spectator has no Side to surrender.</summary>
    public void ConfigureForMode(bool isLan, bool spectating = false)
    {
        surrenderButton.Visible = !spectating;
        isLanMatch = isLan;
        heading.Text = isLan ? "LAN Match" : "Paused";
        detail.Text = isLan ? "Simulation continues in real time" : "Match suspended";
        restartButton.Visible = !isLan;
        quitButton.Text = isLan ? "Leave Match" : "Quit to Title";
    }

    /// <summary>Asks to confirm Restart, Quit to title or Surrender.</summary>
    public void ShowConfirm(MatchFlowConfirm action)
    {
        if (action == MatchFlowConfirm.None)
        {
            return;
        }

        pendingConfirm = action;
        confirmDialog.Open(action, isLanMatch);
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }

    public void HideConfirm()
    {
        pendingConfirm = MatchFlowConfirm.None;
        confirmDialog.Visible = false;
    }

    /// <summary>Dismisses an open confirmation. False when none was open.</summary>
    public bool CancelConfirm()
    {
        if (pendingConfirm == MatchFlowConfirm.None)
        {
            return false;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        HideConfirm();
        return true;
    }

    /// <summary>Closes the confirmation and raises the confirmed action.</summary>
    public void ConfirmPending()
    {
        MatchFlowConfirm action = pendingConfirm;
        HideConfirm();
        switch (action)
        {
            case MatchFlowConfirm.Restart:
                EmitSignal(SignalName.RestartConfirmed);
                break;
            case MatchFlowConfirm.QuitToTitle:
                EmitSignal(SignalName.QuitToTitleConfirmed);
                break;
            case MatchFlowConfirm.Surrender:
                EmitSignal(SignalName.SurrenderConfirmed);
                break;
        }
    }

    public void OnResumePressed() => EmitSignal(SignalName.ResumeRequested);

    public void OnSettingsPressed() => EmitSignal(SignalName.SettingsRequested);

    public void OnControlsPressed() => EmitSignal(SignalName.ControlsRequested);

    public void OnFieldGuidePressed() => EmitSignal(SignalName.FieldGuideRequested);

    public void OnSurrenderPressed() => EmitSignal(SignalName.SurrenderRequested);

    public void OnRestartPressed() => EmitSignal(SignalName.RestartRequested);

    public void OnQuitPressed() => EmitSignal(SignalName.QuitRequested);
}
