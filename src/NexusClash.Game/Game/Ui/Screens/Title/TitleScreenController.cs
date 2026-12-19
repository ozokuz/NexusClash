using System;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Dialogs.FieldGuide;
using NexusClash.Ui.Dialogs.Settings;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Replays;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Drives the title menu authored in title_menu.tscn: Create Match, Join Match, Replays, Settings,
/// Controls, Field Guide, Changelog and Quit over the slowly orbiting arena diorama. Match setup
/// (<see cref="MatchSetupPanel"/>), the Join Match address dialog (<see cref="JoinMatchDialog"/>), the
/// Replays screen (<see cref="ReplaysView"/>) and the Changelog (<see cref="ChangelogView"/>) are scenes of their own; this menu opens them and keeps
/// its actions disabled while any overlay is open. A successful join opens Match setup as the Guest.
/// When the LAN session ended without the player choosing it ("Host closed the match"), the menu shows
/// why until the player opens Match setup or Join Match.
/// Restores normal time scale on entry.
/// </summary>
public sealed partial class TitleScreenController : CanvasLayer
{
    [Export] private UiPanel _card = null!;
    [Export] private UiButton _createMatchButton = null!;
    [Export] private UiButton _joinMatchButton = null!;
    [Export] private UiButton _replaysButton = null!;
    [Export] private UiButton _settingsButton = null!;
    [Export] private UiButton _controlsButton = null!;
    [Export] private UiButton _fieldGuideButton = null!;
    [Export] private UiButton _changelogButton = null!;
    [Export] private UiButton _quitButton = null!;
    [Export] private Label _footer = null!;
    [Export] private Label _notice = null!;
    [Export] private JoinMatchDialog _joinMatch = null!;
    [Export] private MatchSetupPanel _matchSetup = null!;
    [Export] private ChangelogView _changelog = null!;
    [Export] private ReplaysView _replays = null!;
    [Export] private TitleCameraOrbit? _cameraOrbit;
    [Export] private SettingsPanel? _settingsPanel;
    [Export] private ControlsOverlay? _controlsOverlay;
    [Export] private FieldGuide? _fieldGuide;

    private Control? _lastTitleSelection;

    public UiButton CreateMatchButton => _createMatchButton;
    public UiButton JoinMatchButton => _joinMatchButton;
    public UiButton ReplaysButton => _replaysButton;
    public UiButton SettingsButton => _settingsButton;
    public UiButton ControlsButton => _controlsButton;
    public UiButton FieldGuideButton => _fieldGuideButton;
    public UiButton ChangelogButton => _changelogButton;
    public UiButton QuitButton => _quitButton;
    public UiPanel Card => _card;
    /// <summary>Why the last LAN session ended, when the other player ended it; hidden otherwise.</summary>
    public Label NoticeLabel => _notice;
    public ChangelogView Changelog => _changelog;
    public Control ChangelogOverlay => _changelog;
    public UiPanel ChangelogCard => _changelog.Card;
    public UiButton CloseChangelogButton => _changelog.CloseButton;
    public bool IsChangelogOpen => _changelog.Visible;
    public ReplaysView Replays => _replays;
    public bool IsReplaysOpen => _replays.IsOpen;
    public MatchSetupPanel MatchSetup => _matchSetup;
    public bool IsMatchSetupOpen => _matchSetup.IsOpen;
    public JoinMatchDialog JoinMatch => _joinMatch;
    public bool IsJoinMatchOpen => _joinMatch.IsOpen;
    public TitleCameraOrbit? CameraOrbit => _cameraOrbit;
    private bool IsHelpOpen => SettingsPanel.IsOpenIn(this) || ControlsOverlay.IsOpenIn(this) || FieldGuide.IsOpenIn(this);

    public static string AppVersion =>
        ProjectSettings.GetSetting("application/config/version", "2.0.0").AsString();

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Engine.TimeScale = 1.0;
        GameSettings.From(this)?.ApplyAll();
        var lan = LanSession.From(this);
        if (lan != null && lan.Phase == LanSessionPhase.Interrupted)
        {
            lan.ShutdownSession(silent: true);
        }

        _footer.Text = $"v{AppVersion}  ·  School project  ·  F1 controls";
        _createMatchButton.GrabFocus();
        ShowSessionNotice();
        if (SceneRoutes.TakeOpenMatchSetupRequest())
        {
            if (lan != null && lan.IsLanGuest)
            {
                OpenMatchSetupAsGuest();
                return;
            }

            _lastTitleSelection = _createMatchButton;
            _matchSetup.Open(SceneRoutes.CurrentMatchSettings);
            UpdateTitleActionsInteractable();
        }
    }

    public override void _ExitTree()
    {
        if (FieldGuide.Find(this) is FieldGuide guide)
        {
            guide.VisibilityChanged -= HandleHelpOverlayChanged;
        }

        if (SettingsPanel.Find(this) is SettingsPanel settings)
        {
            settings.VisibilityChanged -= HandleHelpOverlayChanged;
        }

        if (ControlsOverlay.Find(this) is ControlsOverlay controls)
        {
            controls.VisibilityChanged -= HandleHelpOverlayChanged;
        }
    }

    private void HandleHelpOverlayChanged(bool _)
    {
        UpdateTitleActionsInteractable();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsHelpOpen || ControlsOverlay.IsOpenOrJustClosedIn(this))
        {
            return;
        }

        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        if (IsChangelogOpen)
        {
            if (key.Keycode == Key.Escape)
            {
                CloseChangelog();
                GetViewport()?.SetInputAsHandled();
            }
            return;
        }

        if (IsReplaysOpen)
        {
            if (key.Keycode == Key.Escape)
            {
                CloseReplays();
                GetViewport()?.SetInputAsHandled();
            }
            return;
        }

        if (IsMatchSetupOpen)
        {
            if (key.Keycode == Key.Escape)
            {
                if (_matchSetup.IsConfirmOpen)
                {
                    _matchSetup.DismissConfirm();
                }
                else
                {
                    _matchSetup.Cancel();
                }

                GetViewport()?.SetInputAsHandled();
            }
            return;
        }

        if (IsJoinMatchOpen && _joinMatch.HandleKey(key))
        {
            GetViewport()?.SetInputAsHandled();
        }
    }

    /// <summary>The Create Match button: opens Match setup as Host.</summary>
    public void OpenMatchSetup()
    {
        HideNotice();
        _lastTitleSelection = _createMatchButton;
        _matchSetup.Open();
        UpdateTitleActionsInteractable();
    }

    private void OnMatchSetupClosed()
    {
        ShowSessionNotice();
        UpdateTitleActionsInteractable();
    }

    /// <summary>Shows the Host's Match setup on the Guest once Join Match has connected.</summary>
    public void OpenMatchSetupAsGuest()
    {
        _lastTitleSelection = _joinMatchButton;
        _matchSetup.OpenAsGuest();
        UpdateTitleActionsInteractable();
    }

    /// <summary>The Join Match button: opens the address dialog.</summary>
    public void OpenJoinMatch()
    {
        HideNotice();
        _lastTitleSelection = _joinMatchButton;
        _joinMatch.Open();
        UpdateTitleActionsInteractable();
    }

    private void ShowSessionNotice()
    {
        string text = LanSession.From(this)?.TakeTitleNotice() ?? string.Empty;
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        UiKit.SetText(_notice, text);
        _notice.Visible = true;
    }

    private void HideNotice()
    {
        _notice.Visible = false;
    }

    public void ConnectToHost() => _joinMatch.Connect();

    public void CancelJoinMatch()
    {
        _joinMatch.Cancel();
        UpdateTitleActionsInteractable();
    }

    public void OpenSettings()
    {
        _lastTitleSelection = _settingsButton;
        (ResolveDialog(_settingsPanel) ?? SettingsPanel.Ensure(GetParent())).Open();
        UpdateTitleActionsInteractable();
    }

    public void OpenControls()
    {
        _lastTitleSelection = _controlsButton;
        (ResolveDialog(_controlsOverlay) ?? ControlsOverlay.Ensure(GetParent())).Open();
        UpdateTitleActionsInteractable();
    }

    public void OpenFieldGuide()
    {
        _lastTitleSelection = _fieldGuideButton;
        (ResolveDialog(_fieldGuide) ?? FieldGuide.Ensure(GetParent())).Open();
        UpdateTitleActionsInteractable();
    }

    public void OpenChangelog()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _lastTitleSelection = _changelogButton;
        _changelog.Visible = true;
        UpdateTitleActionsInteractable();
        if (CloseChangelogButton.IsInsideTree())
        {
            CloseChangelogButton.GrabFocus();
        }
    }

    public void CloseChangelog()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _changelog.Visible = false;
        UpdateTitleActionsInteractable();
    }

    /// <summary>The Replays button: lists the saved Replays.</summary>
    public void OpenReplays()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        HideNotice();
        _lastTitleSelection = _replaysButton;
        _replays.Open();
        UpdateTitleActionsInteractable();
        if (_replays.CloseButton.IsInsideTree())
        {
            _replays.CloseButton.GrabFocus();
        }
    }

    public void CloseReplays()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _replays.Close();
        UpdateTitleActionsInteractable();
    }

    public void QuitGame()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        LanSession.From(this)?.ShutdownSession(silent: true);
        Engine.TimeScale = 1.0;
        GetTree()?.Quit();
    }

    /// <summary>
    /// Connects the Settings, Controls and Field Guide dialogs so they disable title actions while open.
    /// Uses the scene-authored dialogs when exported, falling back to lazy creation for standalone tests.
    /// </summary>
    public void EnsureTitleUi()
    {
        SettingsPanel settings = ResolveDialog(_settingsPanel) ?? SettingsPanel.Ensure(GetParent());
        ControlsOverlay controls = ResolveDialog(_controlsOverlay) ?? ControlsOverlay.Ensure(GetParent());
        FieldGuide guide = ResolveDialog(_fieldGuide) ?? FieldGuide.Ensure(GetParent());
        settings.VisibilityChanged -= HandleHelpOverlayChanged;
        settings.VisibilityChanged += HandleHelpOverlayChanged;
        controls.VisibilityChanged -= HandleHelpOverlayChanged;
        controls.VisibilityChanged += HandleHelpOverlayChanged;
        guide.VisibilityChanged -= HandleHelpOverlayChanged;
        guide.VisibilityChanged += HandleHelpOverlayChanged;
    }

    private static T? ResolveDialog<T>(T? authored) where T : Node =>
        authored != null && GodotObject.IsInstanceValid(authored) && !authored.IsQueuedForDeletion() ? authored : null;

    public UiButton[] GetTitleActionButtons()
    {
        return new[]
        {
            _createMatchButton,
            _joinMatchButton,
            _replaysButton,
            _settingsButton,
            _controlsButton,
            _fieldGuideButton,
            _changelogButton,
            _quitButton
        };
    }

    private void UpdateTitleActionsInteractable()
    {
        bool blocked = IsMatchSetupOpen || IsJoinMatchOpen || IsChangelogOpen || IsReplaysOpen || IsHelpOpen;
        foreach (UiButton btn in GetTitleActionButtons())
        {
            btn.Interactable = !blocked;
        }

        SetCardShown(!blocked);
    }

    /// <summary>
    /// Hides the card under an overlay, remembering the focused title button, and brings it back
    /// with that button focused once the last overlay closes.
    /// </summary>
    private void SetCardShown(bool shown)
    {
        if (_card.Visible == shown)
        {
            return;
        }

        // An overlay opened without a title button (F1 for Controls) returns to whatever had focus.
        if (!shown && _lastTitleSelection == null && GetViewport()?.GuiGetFocusOwner() is Control focused && _card.IsAncestorOf(focused))
        {
            _lastTitleSelection = focused;
        }

        _card.Visible = shown;
        if (!shown)
        {
            return;
        }

        Control focus = _lastTitleSelection != null && _lastTitleSelection.IsInsideTree() ? _lastTitleSelection : _createMatchButton;
        _lastTitleSelection = null;
        if (focus.IsInsideTree())
        {
            focus.GrabFocus();
        }
    }
}
