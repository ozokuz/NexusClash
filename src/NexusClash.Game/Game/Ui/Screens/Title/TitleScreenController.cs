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
    [Export] private UiPanel card = null!;
    [Export] private UiButton createMatchButton = null!;
    [Export] private UiButton joinMatchButton = null!;
    [Export] private UiButton replaysButton = null!;
    [Export] private UiButton settingsButton = null!;
    [Export] private UiButton controlsButton = null!;
    [Export] private UiButton fieldGuideButton = null!;
    [Export] private UiButton changelogButton = null!;
    [Export] private UiButton quitButton = null!;
    [Export] private Label footer = null!;
    [Export] private Label notice = null!;
    [Export] private JoinMatchDialog joinMatch = null!;
    [Export] private MatchSetupPanel matchSetup = null!;
    [Export] private ChangelogView changelog = null!;
    [Export] private ReplaysView replays = null!;
    [Export] private TitleCameraOrbit? cameraOrbit;
    [Export] private SettingsPanel? settingsPanel;
    [Export] private ControlsOverlay? controlsOverlay;
    [Export] private FieldGuide? fieldGuide;

    private Control? lastTitleSelection;

    public UiButton CreateMatchButton => createMatchButton;
    public UiButton JoinMatchButton => joinMatchButton;
    public UiButton ReplaysButton => replaysButton;
    public UiButton SettingsButton => settingsButton;
    public UiButton ControlsButton => controlsButton;
    public UiButton FieldGuideButton => fieldGuideButton;
    public UiButton ChangelogButton => changelogButton;
    public UiButton QuitButton => quitButton;
    public UiPanel Card => card;
    /// <summary>Why the last LAN session ended, when the other player ended it; hidden otherwise.</summary>
    public Label NoticeLabel => notice;
    public ChangelogView Changelog => changelog;
    public Control ChangelogOverlay => changelog;
    public UiPanel ChangelogCard => changelog.Card;
    public UiButton CloseChangelogButton => changelog.CloseButton;
    public bool IsChangelogOpen => changelog.Visible;
    public ReplaysView Replays => replays;
    public bool IsReplaysOpen => replays.IsOpen;
    public MatchSetupPanel MatchSetup => matchSetup;
    public bool IsMatchSetupOpen => matchSetup.IsOpen;
    public JoinMatchDialog JoinMatch => joinMatch;
    public bool IsJoinMatchOpen => joinMatch.IsOpen;
    public TitleCameraOrbit? CameraOrbit => cameraOrbit;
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

        footer.Text = $"v{AppVersion}  ·  School project  ·  F1 controls";
        createMatchButton.GrabFocus();
        ShowSessionNotice();
        if (SceneRoutes.TakeOpenMatchSetupRequest())
        {
            if (lan != null && lan.IsLanGuest)
            {
                OpenMatchSetupAsGuest();
                return;
            }

            lastTitleSelection = createMatchButton;
            matchSetup.Open(SceneRoutes.CurrentMatchSettings);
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
                if (matchSetup.IsConfirmOpen)
                {
                    matchSetup.DismissConfirm();
                }
                else
                {
                    matchSetup.Cancel();
                }

                GetViewport()?.SetInputAsHandled();
            }
            return;
        }

        if (IsJoinMatchOpen && joinMatch.HandleKey(key))
        {
            GetViewport()?.SetInputAsHandled();
        }
    }

    /// <summary>The Create Match button: opens Match setup as Host.</summary>
    public void OpenMatchSetup()
    {
        HideNotice();
        lastTitleSelection = createMatchButton;
        matchSetup.Open();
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
        lastTitleSelection = joinMatchButton;
        matchSetup.OpenAsGuest();
        UpdateTitleActionsInteractable();
    }

    /// <summary>The Join Match button: opens the address dialog.</summary>
    public void OpenJoinMatch()
    {
        HideNotice();
        lastTitleSelection = joinMatchButton;
        joinMatch.Open();
        UpdateTitleActionsInteractable();
    }

    private void ShowSessionNotice()
    {
        string text = LanSession.From(this)?.TakeTitleNotice() ?? string.Empty;
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        UiKit.SetText(notice, text);
        notice.Visible = true;
    }

    private void HideNotice()
    {
        notice.Visible = false;
    }

    public void ConnectToHost() => joinMatch.Connect();

    public void CancelJoinMatch()
    {
        joinMatch.Cancel();
        UpdateTitleActionsInteractable();
    }

    public void OpenSettings()
    {
        lastTitleSelection = settingsButton;
        (ResolveDialog(settingsPanel) ?? SettingsPanel.Ensure(GetParent())).Open();
        UpdateTitleActionsInteractable();
    }

    public void OpenControls()
    {
        lastTitleSelection = controlsButton;
        (ResolveDialog(controlsOverlay) ?? ControlsOverlay.Ensure(GetParent())).Open();
        UpdateTitleActionsInteractable();
    }

    public void OpenFieldGuide()
    {
        lastTitleSelection = fieldGuideButton;
        (ResolveDialog(fieldGuide) ?? FieldGuide.Ensure(GetParent())).Open();
        UpdateTitleActionsInteractable();
    }

    public void OpenChangelog()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        lastTitleSelection = changelogButton;
        changelog.Visible = true;
        UpdateTitleActionsInteractable();
        if (CloseChangelogButton.IsInsideTree())
        {
            CloseChangelogButton.GrabFocus();
        }
    }

    public void CloseChangelog()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        changelog.Visible = false;
        UpdateTitleActionsInteractable();
    }

    /// <summary>The Replays button: lists the saved Replays.</summary>
    public void OpenReplays()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        HideNotice();
        lastTitleSelection = replaysButton;
        replays.Open();
        UpdateTitleActionsInteractable();
        if (replays.CloseButton.IsInsideTree())
        {
            replays.CloseButton.GrabFocus();
        }
    }

    public void CloseReplays()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        replays.Close();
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
        SettingsPanel settings = ResolveDialog(settingsPanel) ?? SettingsPanel.Ensure(GetParent());
        ControlsOverlay controls = ResolveDialog(controlsOverlay) ?? ControlsOverlay.Ensure(GetParent());
        FieldGuide guide = ResolveDialog(fieldGuide) ?? FieldGuide.Ensure(GetParent());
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
            createMatchButton,
            joinMatchButton,
            replaysButton,
            settingsButton,
            controlsButton,
            fieldGuideButton,
            changelogButton,
            quitButton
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
        if (card.Visible == shown)
        {
            return;
        }

        // An overlay opened without a title button (F1 for Controls) returns to whatever had focus.
        if (!shown && lastTitleSelection == null && GetViewport()?.GuiGetFocusOwner() is Control focused && card.IsAncestorOf(focused))
        {
            lastTitleSelection = focused;
        }

        card.Visible = shown;
        if (!shown)
        {
            return;
        }

        Control focus = lastTitleSelection != null && lastTitleSelection.IsInsideTree() ? lastTitleSelection : createMatchButton;
        lastTitleSelection = null;
        if (focus.IsInsideTree())
        {
            focus.GrabFocus();
        }
    }
}
