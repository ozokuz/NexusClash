using System;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Systems.Construction;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Dialogs.FieldGuide;
using NexusClash.Ui.Dialogs.Settings;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Pause;
using NexusClash.Ui.Screens.Result;

namespace NexusClash.Ui.Screens;

/// <summary>
/// Coordinates the in-match screens authored in match_flow.tscn: which of the pause menu
/// (with its Restart/Quit/Surrender confirmation), Victory, Defeat and Interrupted screens shows,
/// Engine.TimeScale freezing/restoration, Escape priority, the F3 debug menu and the scene
/// routes the screens ask for. Each screen owns its own layout and wording. The pause card hides
/// while Settings, Controls or Field Guide is open over it, so only that dialog shows.
/// </summary>
public sealed partial class MatchFlowController : CanvasLayer
{
    public const int SortingOrder = 50;
    public const string ScenePath = "res://Game/Ui/Screens/match_flow.tscn";

    public bool IsLanMatch => LanSession.From(this)?.IsLanMatch ?? false;

    /// <summary>The match flow of <paramref name="context"/>'s match scene, if it has one.</summary>
    public static MatchFlowController? Find(Node? context) => UiGroups.First<MatchFlowController>(context, UiGroups.MatchFlow);

    /// <summary>True while a match screen other than Playing, or the Controls overlay, covers the match in <paramref name="context"/>'s tree.</summary>
    public static bool IsOverlayActiveIn(Node? context) =>
        Find(context)?.CurrentScreen is MatchFlowScreen screen && screen != MatchFlowScreen.Playing
        || ControlsOverlay.IsOpenIn(context);

    private BuildingPlacementController? placementController;
    private MatchController? boundMatch;
    private MatchFlowScreen currentScreen = MatchFlowScreen.Playing;

    [Export] private PauseMenu pauseMenu = null!;
    [Export] private ConfirmDialog confirmDialog = null!;
    [Export] private MatchResultScreen victoryScreen = null!;
    [Export] private MatchResultScreen defeatScreen = null!;
    [Export] private InterruptedScreen interruptedScreen = null!;
    [Export] private MatchDebugMenu? debugMenu;
    [Export] private ControlsOverlay? controlsOverlay;
    [Export] private SettingsPanel? settingsPanel;
    [Export] private FieldGuide? fieldGuide;
    private bool joined;

    public event Action<MatchFlowScreen>? ScreenChanged;

    public MatchFlowScreen CurrentScreen => currentScreen;
    public bool IsPaused => currentScreen == MatchFlowScreen.Paused;
    public bool IsDebugMenuOpen => debugMenu != null && debugMenu.IsOpen;
    /// <summary>Simulated match time: whole ticks run, so it freezes while paused and runs fast at 8×.</summary>
    public float MatchElapsedSeconds => boundMatch?.ElapsedSeconds ?? 0f;
    public bool IsPauseScreenVisible => pauseMenu != null && pauseMenu.Root.Visible;
    public bool IsVictoryScreenVisible => victoryScreen != null && victoryScreen.Root.Visible;
    public bool IsDefeatScreenVisible => defeatScreen != null && defeatScreen.Root.Visible;
    public bool IsInterruptedScreenVisible => interruptedScreen != null && interruptedScreen.Root.Visible;
    public bool IsConfirmVisible => confirmDialog != null && confirmDialog.Root.Visible;
    public MatchFlowConfirm PendingConfirm => leaveSessionPending ? MatchFlowConfirm.LeaveSession : pauseMenu.PendingConfirm;
    public UiPanel? PauseCard => pauseMenu?.Card;
    public UiPanel? ConfirmCard => confirmDialog?.Card;
    public UiPanel? VictoryCard => victoryScreen?.Card;
    public UiPanel? DefeatCard => defeatScreen?.Card;
    public UiPanel? InterruptedCard => interruptedScreen?.Card;
    public Label? InterruptedHeading => interruptedScreen?.Heading;
    public Label? InterruptedDetail => interruptedScreen?.Detail;
    public UiButton? InterruptedReturnButton => interruptedScreen?.ReturnButton;
    public Label? ConfirmHeading => confirmDialog?.Heading;
    public UiButton? ConfirmCancelButton => confirmDialog?.CancelButton;
    public UiButton? ConfirmActionButton => confirmDialog?.ActionButton;
    public UiButton? PauseResumeButton => pauseMenu?.ResumeButton;
    public UiButton? PauseSettingsButton => pauseMenu?.SettingsButton;
    public UiButton? PauseControlsButton => pauseMenu?.ControlsButton;
    public UiButton? PauseFieldGuideButton => pauseMenu?.FieldGuideButton;
    public UiButton? PauseSurrenderButton => pauseMenu?.SurrenderButton;
    public UiButton? PauseRestartButton => pauseMenu?.RestartButton;
    public Label? ConfirmDetail => confirmDialog?.Detail;
    public Label? VictoryHeading => victoryScreen?.Heading;
    public Label? VictoryReasonText => victoryScreen?.ReasonText;
    public Label? DefeatReasonText => defeatScreen?.ReasonText;
    public UiButton? PauseQuitButton => pauseMenu?.QuitButton;
    public Label? VictorySummaryText => victoryScreen?.SummaryText;
    public Label? DefeatSummaryText => defeatScreen?.SummaryText;
    public UiCostRow? VictoryStockpileRow => victoryScreen?.StockpileRow;
    public UiCostRow? DefeatStockpileRow => defeatScreen?.StockpileRow;
    public UiButton? VictoryRestartButton => victoryScreen?.RestartButton;
    public UiButton? VictoryBackToMatchSetupButton => victoryScreen?.BackToMatchSetupButton;
    public UiButton? VictoryQuitToTitleButton => victoryScreen?.QuitToTitleButton;
    public UiButton? DefeatRestartButton => defeatScreen?.RestartButton;
    public UiButton? DefeatBackToMatchSetupButton => defeatScreen?.BackToMatchSetupButton;
    public UiButton? DefeatQuitToTitleButton => defeatScreen?.QuitToTitleButton;
    public Label? VictoryStatusText => victoryScreen?.StatusText;
    public Label? DefeatStatusText => defeatScreen?.StatusText;

    /// <summary>Instances match_flow.tscn.</summary>
    public static MatchFlowController Instantiate()
    {
        return ResourceCache.Load<PackedScene>(ScenePath).Instantiate<MatchFlowController>();
    }

    public override void _EnterTree()
    {
        ProcessMode = ProcessModeEnum.Always;
        Layer = SortingOrder;
        if (!UiGroups.JoinAsOnly(this, UiGroups.MatchFlow))
        {
            return;
        }

        joined = true;
        Engine.TimeScale = 1.0;
    }

    public override void _Ready()
    {
        BindSession(LanSession.From(this));
        if (settingsPanel != null)
        {
            settingsPanel.VisibilityChanged += HandleHelpDialogChanged;
        }

        if (controlsOverlay != null)
        {
            controlsOverlay.VisibilityChanged += HandleHelpDialogChanged;
        }

        if (fieldGuide != null)
        {
            fieldGuide.VisibilityChanged += HandleHelpDialogChanged;
        }

        SetScreen(MatchFlowScreen.Playing, applyTimeScale: true);
    }

    public override void _ExitTree()
    {
        UnbindSession();
        UnbindReplayRecorder();
        if (settingsPanel != null)
        {
            settingsPanel.VisibilityChanged -= HandleHelpDialogChanged;
        }

        if (controlsOverlay != null)
        {
            controlsOverlay.VisibilityChanged -= HandleHelpDialogChanged;
        }

        if (fieldGuide != null)
        {
            fieldGuide.VisibilityChanged -= HandleHelpDialogChanged;
        }

        if (boundMatch != null)
        {
            boundMatch.MatchEnded -= HandleMatchEnded;
        }

        if (joined)
        {
            joined = false;
            Engine.TimeScale = 1.0;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Escape)
            {
                HandleEscapePressed();
                GetViewport()?.SetInputAsHandled();
            }
            else if (key.Keycode == Key.F3)
            {
                ToggleDebugMenu();
                GetViewport()?.SetInputAsHandled();
            }
        }
    }

    public void BindMatch(MatchController match)
    {
        if (boundMatch == match)
        {
            return;
        }

        if (boundMatch != null)
        {
            boundMatch.MatchEnded -= HandleMatchEnded;
        }

        boundMatch = match;
        if (boundMatch != null)
        {
            boundMatch.MatchEnded += HandleMatchEnded;
            if (boundMatch.HasMatchEnded)
            {
                HandleMatchEnded(boundMatch.Result);
            }
        }
    }

    public void BindPlacementController(BuildingPlacementController controller)
    {
        placementController = controller;
    }

    public void HandleEscapePressed()
    {
        if (ControlsOverlay.Find(this) is ControlsOverlay controls && controls.IsOpen)
        {
            controls.Close();
            return;
        }

        if (FieldGuide.Find(this) is FieldGuide guide && guide.IsOpen)
        {
            guide.Close();
            return;
        }

        if (SettingsPanel.Find(this) is SettingsPanel settings && settings.IsOpen)
        {
            settings.Close();
            return;
        }

        if (IsDebugMenuOpen)
        {
            CloseDebugMenu();
            return;
        }

        if (DismissConfirm())
        {
            return;
        }

        if (currentScreen == MatchFlowScreen.Victory
            || currentScreen == MatchFlowScreen.Defeat
            || currentScreen == MatchFlowScreen.Interrupted)
        {
            return;
        }

        if (boundMatch != null && boundMatch.HasMatchEnded)
        {
            return;
        }

        if (currentScreen == MatchFlowScreen.Playing
            && placementController != null
            && placementController.IsPlacing)
        {
            placementController.CancelPlacement();
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            return;
        }

        if (currentScreen == MatchFlowScreen.Playing)
        {
            PauseMatch();
        }
        else if (currentScreen == MatchFlowScreen.Paused)
        {
            ResumeMatch();
        }
    }

    public void PauseMatch()
    {
        if (currentScreen != MatchFlowScreen.Playing)
        {
            return;
        }

        if (boundMatch != null && boundMatch.HasMatchEnded)
        {
            return;
        }

        if (placementController != null && placementController.IsPlacing)
        {
            placementController.CancelPlacement();
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        SetScreen(MatchFlowScreen.Paused, applyTimeScale: true);
    }

    public void ResumeMatch()
    {
        if (currentScreen != MatchFlowScreen.Paused)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        SetScreen(MatchFlowScreen.Playing, applyTimeScale: true);
    }

    public void OpenSettings() => (ResolveDialog(settingsPanel) ?? SettingsPanel.Ensure(GetParent())).Open();

    public void OpenControls() => (ResolveDialog(controlsOverlay) ?? ControlsOverlay.Ensure(GetParent())).Open();

    public void OpenFieldGuide() => (ResolveDialog(fieldGuide) ?? FieldGuide.Ensure(GetParent())).Open();

    private static T? ResolveDialog<T>(T? authored) where T : Node =>
        authored != null && GodotObject.IsInstanceValid(authored) && !authored.IsQueuedForDeletion() ? authored : null;

    public void RequestRestart()
    {
        if (IsLanMatch)
        {
            return;
        }

        ShowConfirm(MatchFlowConfirm.Restart);
    }

    /// <summary>Asks to confirm Quit to title; in a LAN match the confirmation says it counts as a Surrender.</summary>
    public void RequestQuitToTitle() => ShowConfirm(MatchFlowConfirm.QuitToTitle);

    /// <summary>Asks to confirm Surrender, in Solo and LAN alike.</summary>
    public void RequestSurrender() => ShowConfirm(MatchFlowConfirm.Surrender);

    /// <summary>Surrenders the match for the local side; the other side wins at once. A Spectator has none.</summary>
    public void SurrenderMatch()
    {
        if (boundMatch?.ControlledSide is not SideId side)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        boundMatch.Surrender(side);
    }

    /// <summary>Confirmed Quit to title from the pause menu: in a LAN match it surrenders before leaving.</summary>
    public void ConfirmQuitToTitle()
    {
        if (IsLanMatch)
        {
            LeaveLanMatch();
            return;
        }

        QuitToTitle();
    }

    /// <summary>
    /// Leaves a LAN match mid-play. Leaving counts as a Surrender: the Guest sends it to the Host,
    /// the Host applies and broadcasts it, and only then does the session notify the peer and close.
    /// </summary>
    public void LeaveLanMatch()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        if (boundMatch?.ControlledSide is SideId side)
        {
            boundMatch.Surrender(side);
        }

        var lan = LanSession.From(this);
        if (lan != null)
        {
            lan.LeaveMatch(SceneRoutes.LoadTitleScene);
            return;
        }

        SceneRoutes.LoadTitleScene();
    }

    /// <summary>The confirmation's action button: carries out the pause menu's or the result screen's pending action.</summary>
    public void ConfirmPendingAction()
    {
        if (leaveSessionPending)
        {
            HideLeaveSessionConfirm();
            LeaveSessionNow();
            return;
        }

        pauseMenu.ConfirmPending();
    }

    /// <summary>The confirmation's cancel button: closes it without doing anything.</summary>
    public void CancelConfirm() => DismissConfirm();

    private bool DismissConfirm()
    {
        if (!leaveSessionPending)
        {
            return pauseMenu.CancelConfirm();
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        HideLeaveSessionConfirm();
        return true;
    }

    private void HandleHelpDialogChanged(bool _) => RefreshPauseCard();

    /// <summary>Hides the pause card while a help dialog covers it.</summary>
    private void RefreshPauseCard()
    {
        bool helpOpen = SettingsPanel.IsOpenIn(this) || ControlsOverlay.IsOpenIn(this) || FieldGuide.IsOpenIn(this);
        pauseMenu.Card.Visible = !helpOpen;
    }

    public void HandleControlsOverlayChanged(bool open)
    {
        if (currentScreen != MatchFlowScreen.Playing)
        {
            return;
        }

        if (open && placementController != null && placementController.IsPlacing)
        {
            placementController.CancelPlacement();
        }

        if (!IsLanMatch)
        {
            Engine.TimeScale = open ? 0.0 : 1.0;
        }
    }

    /// <summary>Replays a Solo match with the same Match settings (result screen or confirmed pause Restart).</summary>
    public void RestartMatch()
    {
        if (IsLanMatch)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        SceneRoutes.LoadMatchScene();
    }

    /// <summary>
    /// Result screen: back to the title scene with Match setup open on the settings just played. The
    /// LAN Host keeps the session and the Guest follows; the LAN Guest has no such button.
    /// </summary>
    public void BackToMatchSetup()
    {
        ResultScreenRole role = CurrentRole;
        if (role == ResultScreenRole.LanGuest || (role == ResultScreenRole.LanHost && !IsOnResultScreen))
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        var lan = LanSession.From(this);
        if (role == ResultScreenRole.LanHost && lan != null && lan.IsLanHost && lan.IsOnResultScreen)
        {
            lan.ReturnToMatchSetup();
            return;
        }

        SceneRoutes.LoadTitleSceneWithMatchSetup();
    }

    public void QuitToTitle()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        LanSession.From(this)?.ShutdownSession(silent: true);
        SceneRoutes.LoadTitleScene();
    }

    public void ToggleDebugMenu()
    {
        if (IsLanMatch)
        {
            return;
        }

        if (IsDebugMenuOpen)
        {
            CloseDebugMenu();
            return;
        }

        if (IsOverlayActiveIn(this) || SettingsPanel.IsOpenIn(this) || boundMatch == null
            || !boundMatch.IsInitialized || boundMatch.HasMatchEnded)
        {
            return;
        }

        if (debugMenu == null)
        {
            debugMenu = MatchDebugMenu.Instantiate();
            AddChild(debugMenu);
            debugMenu.CloseRequested += CloseDebugMenu;
        }
        debugMenu.Open(boundMatch);
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }

    public void CloseDebugMenu()
    {
        if (debugMenu != null)
        {
            debugMenu.Close();
        }
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }

    private void ShowConfirm(MatchFlowConfirm action)
    {
        if (currentScreen != MatchFlowScreen.Paused)
        {
            return;
        }

        pauseMenu.ShowConfirm(action);
    }

    private void SetScreen(MatchFlowScreen next, bool applyTimeScale)
    {
        currentScreen = next;

        if (next != MatchFlowScreen.Playing && debugMenu != null && debugMenu.IsOpen)
        {
            debugMenu.Root.Visible = false;
        }

        if (next != MatchFlowScreen.Paused)
        {
            pauseMenu.HideConfirm();
            FieldGuide.Find(this)?.Close();
            SettingsPanel.Find(this)?.Close();
        }

        if (next == MatchFlowScreen.Paused)
        {
            pauseMenu.ConfigureForMode(IsLanMatch, boundMatch != null && boundMatch.IsSpectating);
        }
        else if (next == MatchFlowScreen.Victory || next == MatchFlowScreen.Defeat)
        {
            ConfigureResultScreens();
        }
        else
        {
            HideLeaveSessionConfirm();
        }

        pauseMenu.Root.Visible = next == MatchFlowScreen.Paused;
        victoryScreen.Root.Visible = next == MatchFlowScreen.Victory;
        defeatScreen.Root.Visible = next == MatchFlowScreen.Defeat;
        interruptedScreen.Root.Visible = next == MatchFlowScreen.Interrupted;
        RefreshPauseCard();

        if (applyTimeScale)
        {
            Engine.TimeScale = (IsLanMatch || next == MatchFlowScreen.Playing) ? 1.0 : 0.0;
        }

        ScreenChanged?.Invoke(currentScreen);
    }

    private string BuildMatchSummaryText()
    {
        int? robots = boundMatch != null && boundMatch.IsInitialized && boundMatch.HoldsSeat
            ? boundMatch.GetSide(boundMatch.LocalSide).LiveRobotCount
            : null;
        return MatchSummary.Format(MatchElapsedSeconds, robots);
    }
}
