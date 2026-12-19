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

    [Export] private UiPanel _card = null!;
    [Export] private Label _heading = null!;
    [Export] private Label _detail = null!;
    [Export] private UiButton _resumeButton = null!;
    [Export] private UiButton _settingsButton = null!;
    [Export] private UiButton _controlsButton = null!;
    [Export] private UiButton _fieldGuideButton = null!;
    [Export] private UiButton _surrenderButton = null!;
    [Export] private UiButton _restartButton = null!;
    [Export] private UiButton _quitButton = null!;
    [Export] private ConfirmDialog _confirmDialog = null!;

    private MatchFlowConfirm _pendingConfirm = MatchFlowConfirm.None;
    private bool _isLanMatch;

    public Control Root => this;
    public UiPanel Card => _card;
    public Label Heading => _heading;
    public Label Detail => _detail;
    public UiButton ResumeButton => _resumeButton;
    public UiButton SettingsButton => _settingsButton;
    public UiButton ControlsButton => _controlsButton;
    public UiButton FieldGuideButton => _fieldGuideButton;
    public UiButton SurrenderButton => _surrenderButton;
    public UiButton RestartButton => _restartButton;
    public UiButton QuitButton => _quitButton;
    public ConfirmDialog Confirm => _confirmDialog;
    public MatchFlowConfirm PendingConfirm => _pendingConfirm;

    /// <summary>Words the menu for a Solo or LAN match; a Spectator has no Side to surrender.</summary>
    public void ConfigureForMode(bool isLan, bool spectating = false)
    {
        _surrenderButton.Visible = !spectating;
        _isLanMatch = isLan;
        _heading.Text = isLan ? "LAN Match" : "Paused";
        _detail.Text = isLan ? "Simulation continues in real time" : "Match suspended";
        _restartButton.Visible = !isLan;
        _quitButton.Text = isLan ? "Leave Match" : "Quit to Title";
    }

    /// <summary>Asks to confirm Restart, Quit to title or Surrender.</summary>
    public void ShowConfirm(MatchFlowConfirm action)
    {
        if (action == MatchFlowConfirm.None)
        {
            return;
        }

        _pendingConfirm = action;
        _confirmDialog.Open(action, _isLanMatch);
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }

    public void HideConfirm()
    {
        _pendingConfirm = MatchFlowConfirm.None;
        _confirmDialog.Visible = false;
    }

    /// <summary>Dismisses an open confirmation. False when none was open.</summary>
    public bool CancelConfirm()
    {
        if (_pendingConfirm == MatchFlowConfirm.None)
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
        MatchFlowConfirm action = _pendingConfirm;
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
