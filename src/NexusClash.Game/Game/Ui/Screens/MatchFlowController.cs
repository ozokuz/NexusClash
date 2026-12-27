using System;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Systems.Construction;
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

    private BuildingPlacementController? _placementController;
    private HumanPlayerInput? _playerInput;
    private MatchController? _boundMatch;
    private MatchFlowScreen _currentScreen = MatchFlowScreen.Playing;

    [Export] private PauseMenu _pauseMenu = null!;
    [Export] private ConfirmDialog _confirmDialog = null!;
    [Export] private MatchResultScreen _victoryScreen = null!;
    [Export] private MatchResultScreen _defeatScreen = null!;
    [Export] private InterruptedScreen _interruptedScreen = null!;
    [Export] private MatchDebugMenu? _debugMenu;
    [Export] private ControlsOverlay? _controlsOverlay;
    [Export] private SettingsPanel? _settingsPanel;
    [Export] private FieldGuide? _fieldGuide;
    private bool _joined;

    public event Action<MatchFlowScreen>? ScreenChanged;

    public MatchFlowScreen CurrentScreen => _currentScreen;
    public bool IsPaused => _currentScreen == MatchFlowScreen.Paused;
    public bool IsDebugMenuOpen => _debugMenu != null && _debugMenu.IsOpen;
    /// <summary>Simulated match time: whole ticks run, so it freezes while paused and runs fast at 8×.</summary>
    public float MatchElapsedSeconds => _boundMatch?.ElapsedSeconds ?? 0f;
    public bool IsPauseScreenVisible => _pauseMenu != null && _pauseMenu.Root.Visible;
    public bool IsVictoryScreenVisible => _victoryScreen != null && _victoryScreen.Root.Visible;
    public bool IsDefeatScreenVisible => _defeatScreen != null && _defeatScreen.Root.Visible;
    public bool IsInterruptedScreenVisible => _interruptedScreen != null && _interruptedScreen.Root.Visible;
    public bool IsConfirmVisible => _confirmDialog != null && _confirmDialog.Root.Visible;
    public MatchFlowConfirm PendingConfirm => _leaveSessionPending ? MatchFlowConfirm.LeaveSession : _pauseMenu.PendingConfirm;
    public UiPanel? PauseCard => _pauseMenu?.Card;
    public UiPanel? ConfirmCard => _confirmDialog?.Card;
    public UiPanel? VictoryCard => _victoryScreen?.Card;
    public UiPanel? DefeatCard => _defeatScreen?.Card;
    public UiPanel? InterruptedCard => _interruptedScreen?.Card;
    public Label? InterruptedHeading => _interruptedScreen?.Heading;
    public Label? InterruptedDetail => _interruptedScreen?.Detail;
    public UiButton? InterruptedReturnButton => _interruptedScreen?.ReturnButton;
    public Label? ConfirmHeading => _confirmDialog?.Heading;
    public UiButton? ConfirmCancelButton => _confirmDialog?.CancelButton;
    public UiButton? ConfirmActionButton => _confirmDialog?.ActionButton;
    public UiButton? PauseResumeButton => _pauseMenu?.ResumeButton;
    public UiButton? PauseSettingsButton => _pauseMenu?.SettingsButton;
    public UiButton? PauseControlsButton => _pauseMenu?.ControlsButton;
    public UiButton? PauseFieldGuideButton => _pauseMenu?.FieldGuideButton;
    public UiButton? PauseSurrenderButton => _pauseMenu?.SurrenderButton;
    public UiButton? PauseRestartButton => _pauseMenu?.RestartButton;
    public Label? ConfirmDetail => _confirmDialog?.Detail;
    public Label? VictoryHeading => _victoryScreen?.Heading;
    public Label? VictoryReasonText => _victoryScreen?.ReasonText;
    public Label? DefeatReasonText => _defeatScreen?.ReasonText;
    public UiButton? PauseQuitButton => _pauseMenu?.QuitButton;
    public Label? VictorySummaryText => _victoryScreen?.SummaryText;
    public Label? DefeatSummaryText => _defeatScreen?.SummaryText;
    public UiCostRow? VictoryStockpileRow => _victoryScreen?.StockpileRow;
    public UiCostRow? DefeatStockpileRow => _defeatScreen?.StockpileRow;
    public UiButton? VictoryRestartButton => _victoryScreen?.RestartButton;
    public UiButton? VictoryBackToMatchSetupButton => _victoryScreen?.BackToMatchSetupButton;
    public UiButton? VictoryQuitToTitleButton => _victoryScreen?.QuitToTitleButton;
    public UiButton? DefeatRestartButton => _defeatScreen?.RestartButton;
    public UiButton? DefeatBackToMatchSetupButton => _defeatScreen?.BackToMatchSetupButton;
    public UiButton? DefeatQuitToTitleButton => _defeatScreen?.QuitToTitleButton;
    public Label? VictoryStatusText => _victoryScreen?.StatusText;
    public Label? DefeatStatusText => _defeatScreen?.StatusText;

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

        _joined = true;
        Engine.TimeScale = 1.0;
    }

    public override void _Ready()
    {
        BindSession(LanSession.From(this));
        if (_settingsPanel != null)
        {
            _settingsPanel.VisibilityChanged += HandleHelpDialogChanged;
        }

        if (_controlsOverlay != null)
        {
            _controlsOverlay.VisibilityChanged += HandleHelpDialogChanged;
        }

        if (_fieldGuide != null)
        {
            _fieldGuide.VisibilityChanged += HandleHelpDialogChanged;
        }

        SetScreen(MatchFlowScreen.Playing, applyTimeScale: true);
    }

    public override void _ExitTree()
    {
        UnbindSession();
        UnbindReplayRecorder();
        if (_settingsPanel != null)
        {
            _settingsPanel.VisibilityChanged -= HandleHelpDialogChanged;
        }

        if (_controlsOverlay != null)
        {
            _controlsOverlay.VisibilityChanged -= HandleHelpDialogChanged;
        }

        if (_fieldGuide != null)
        {
            _fieldGuide.VisibilityChanged -= HandleHelpDialogChanged;
        }

        if (_boundMatch != null)
        {
            _boundMatch.MatchEnded -= HandleMatchEnded;
        }

        if (_joined)
        {
            _joined = false;
            Engine.TimeScale = 1.0;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
        {
            HandleEscapePressed();
            GetViewport()?.SetInputAsHandled();
        }
        else if (ControlBindings.Current.IsPress(GameActions.ToggleDebugMenu, @event))
        {
            ToggleDebugMenu();
            GetViewport()?.SetInputAsHandled();
        }
    }

    public void BindMatch(MatchController match)
    {
        if (_boundMatch == match)
        {
            return;
        }

        if (_boundMatch != null)
        {
            _boundMatch.MatchEnded -= HandleMatchEnded;
        }

        _boundMatch = match;
        if (_boundMatch != null)
        {
            _boundMatch.MatchEnded += HandleMatchEnded;
            if (_boundMatch.HasMatchEnded)
            {
                HandleMatchEnded(_boundMatch.Result);
            }
        }
    }

    public void BindPlacementController(BuildingPlacementController controller)
    {
        _placementController = controller;
    }

    public void BindPlayerInput(HumanPlayerInput input)
    {
        _playerInput = input;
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
            settings.GoBack();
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

        if (_currentScreen == MatchFlowScreen.Victory
            || _currentScreen == MatchFlowScreen.Defeat
            || _currentScreen == MatchFlowScreen.Interrupted)
        {
            return;
        }

        if (_boundMatch != null && _boundMatch.HasMatchEnded)
        {
            return;
        }

        if (_currentScreen == MatchFlowScreen.Playing
            && _placementController != null
            && _placementController.IsPlacing)
        {
            _placementController.CancelPlacement();
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            return;
        }

        if (_currentScreen == MatchFlowScreen.Playing && _playerInput?.CancelAim() == true)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            return;
        }

        if (_currentScreen == MatchFlowScreen.Playing)
        {
            PauseMatch();
        }
        else if (_currentScreen == MatchFlowScreen.Paused)
        {
            ResumeMatch();
        }
    }

    public void PauseMatch()
    {
        if (_currentScreen != MatchFlowScreen.Playing)
        {
            return;
        }

        if (_boundMatch != null && _boundMatch.HasMatchEnded)
        {
            return;
        }

        if (_placementController != null && _placementController.IsPlacing)
        {
            _placementController.CancelPlacement();
        }

        _playerInput?.CancelAim();
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        SetScreen(MatchFlowScreen.Paused, applyTimeScale: true);
    }

    public void ResumeMatch()
    {
        if (_currentScreen != MatchFlowScreen.Paused)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        SetScreen(MatchFlowScreen.Playing, applyTimeScale: true);
    }

    public void OpenSettings() => (ResolveDialog(_settingsPanel) ?? SettingsPanel.Ensure(GetParent())).Open();

    public void OpenControls() => (ResolveDialog(_controlsOverlay) ?? ControlsOverlay.Ensure(GetParent())).Open();

    public void OpenFieldGuide() => (ResolveDialog(_fieldGuide) ?? FieldGuide.Ensure(GetParent())).Open();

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
        if (_boundMatch?.SideToSurrender is not SideId side)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _boundMatch.Surrender(side);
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
        if (_boundMatch?.SideToSurrender is SideId side)
        {
            _boundMatch.Surrender(side);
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
        if (_leaveSessionPending)
        {
            HideLeaveSessionConfirm();
            LeaveSessionNow();
            return;
        }

        _pauseMenu.ConfirmPending();
    }

    /// <summary>The confirmation's cancel button: closes it without doing anything.</summary>
    public void CancelConfirm() => DismissConfirm();

    private bool DismissConfirm()
    {
        if (!_leaveSessionPending)
        {
            return _pauseMenu.CancelConfirm();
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
        _pauseMenu.Card.Visible = !helpOpen;
    }

    public void HandleControlsOverlayChanged(bool open)
    {
        if (_currentScreen != MatchFlowScreen.Playing)
        {
            return;
        }

        if (open && _placementController != null && _placementController.IsPlacing)
        {
            _placementController.CancelPlacement();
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

        if (IsOverlayActiveIn(this) || SettingsPanel.IsOpenIn(this) || _boundMatch == null
            || !_boundMatch.IsInitialized || _boundMatch.HasMatchEnded)
        {
            return;
        }

        if (_debugMenu == null)
        {
            _debugMenu = MatchDebugMenu.Instantiate();
            AddChild(_debugMenu);
            _debugMenu.CloseRequested += CloseDebugMenu;
        }
        _debugMenu.Open(_boundMatch);
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }

    public void CloseDebugMenu()
    {
        if (_debugMenu != null)
        {
            _debugMenu.Close();
        }
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }

    private void ShowConfirm(MatchFlowConfirm action)
    {
        if (_currentScreen != MatchFlowScreen.Paused)
        {
            return;
        }

        _pauseMenu.ShowConfirm(action);
    }

    private void SetScreen(MatchFlowScreen next, bool applyTimeScale)
    {
        _currentScreen = next;

        if (next != MatchFlowScreen.Playing && _debugMenu != null && _debugMenu.IsOpen)
        {
            _debugMenu.Root.Visible = false;
        }

        if (next != MatchFlowScreen.Paused)
        {
            _pauseMenu.HideConfirm();
            FieldGuide.Find(this)?.Close();
            SettingsPanel.Find(this)?.Close();
        }

        if (next == MatchFlowScreen.Paused)
        {
            _pauseMenu.ConfigureForMode(IsLanMatch, _boundMatch is { SideToSurrender: null });
        }
        else if (next == MatchFlowScreen.Victory || next == MatchFlowScreen.Defeat)
        {
            ConfigureResultScreens();
        }
        else
        {
            HideLeaveSessionConfirm();
        }

        _pauseMenu.Root.Visible = next == MatchFlowScreen.Paused;
        _victoryScreen.Root.Visible = next == MatchFlowScreen.Victory;
        _defeatScreen.Root.Visible = next == MatchFlowScreen.Defeat;
        _interruptedScreen.Root.Visible = next == MatchFlowScreen.Interrupted;
        RefreshPauseCard();
        if (_pauseMenu.ResumeButton.IsVisibleInTree())
        {
            _pauseMenu.ResumeButton.GrabFocus();
        }

        if (applyTimeScale)
        {
            Engine.TimeScale = (IsLanMatch || next == MatchFlowScreen.Playing) ? 1.0 : 0.0;
        }

        ScreenChanged?.Invoke(_currentScreen);
    }

    private string BuildMatchSummaryText()
    {
        int? units = _boundMatch != null && _boundMatch.IsInitialized && _boundMatch.HoldsSeat
            ? _boundMatch.GetSide(_boundMatch.ControlledSeat ?? _boundMatch.SeatSide).AliveUnitCount
            : null;
        return MatchSummary.Format(MatchElapsedSeconds, units);
    }
}
