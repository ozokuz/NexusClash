using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Systems.Construction;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Hud.IdleFinder;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.Systems.Replays;
using NexusClash.Ui.Hud.Playback;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.Spectator;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Result;
using NexusClash.Ui.World;

namespace NexusClash.Ui.Hud;

/// <summary>
/// The in-match HUD, authored in hud.tscn on its CanvasLayer: Stockpile bar, build bar,
/// placement hint, selection panel (with Conveyor Robot Factory controls), minimap, playback bar,
/// cursor messages, notice line, HQ under attack alert, pause/? buttons, match timer, and selection box.
/// The script binds the match, side, selection and placement to the authored children.
/// </summary>
public sealed partial class ArenaHudController : CanvasLayer
{
    public const string ScenePath = "res://Game/Ui/Hud/hud.tscn";
    public const float HqAlertTop = 64f;
    public const float DefaultHqAlertDuration = 3.2f;

    [Export] private float hqAlertDurationSeconds = DefaultHqAlertDuration;
    [Export] private Control hudRoot = null!;
    [Export] private StockpileBarView stockpileBar = null!;
    [Export] private HBoxContainer topLeftButtons = null!;
    [Export] private Label matchTimerText = null!;
    [Export] private BuildBarView buildBar = null!;
    [Export] private PlacementHintChip placementHint = null!;
    [Export] private SelectionPanelView selectionView = null!;
    [Export] private MinimapView minimapView = null!;
    [Export] private CursorMessageBox cursorMessage = null!;
    [Export] private NoticeLine notice = null!;
    [Export] private UiPanel hqAlertPanel = null!;
    [Export] private Label hqAlertText = null!;
    [Export] private UiButton hudPauseButton = null!;
    [Export] private UiButton hudControlsButton = null!;
    [Export] private UiPanel matchResultPanel = null!;
    [Export] private Label matchResultText = null!;
    [Export] private Panel selectionBox = null!;
    [Export] private SpectatorPanelView spectatorPanel = null!;
    [Export] private PlaybackBarView playbackBar = null!;
    [Export] private IdleFinderView idleFinder = null!;

    private MatchController? boundMatch;
    private MatchFlowController? matchFlow;
    private int displayedMatchSeconds;
    private SideState? playerSide;
    private Stockpile? playerStockpile;
    private SelectionManager? selectionManager;
    private BuildingPlacementController? placementController;
    private HumanPlayerInput? boundInput;
    private float hqAlertTimer;
    private ulong lastTicksUsec;

    public Control HudRoot => hudRoot;
    public StockpileBarView StockpileBar => stockpileBar;
    public BuildBarView BuildBar => buildBar;
    public PlacementHintChip PlacementHint => placementHint;
    public HBoxContainer TopLeftButtons => topLeftButtons;
    public UiButton PauseButton => hudPauseButton;
    public UiButton ControlsButton => hudControlsButton;
    public SelectionPanelView SelectionView => selectionView;
    public SpectatorPanelView SpectatorPanel => spectatorPanel;
    public PlaybackBarView PlaybackBar => playbackBar;
    public IdleFinderView IdleFinder => idleFinder;
    public MinimapView Minimap => minimapView;
    public UiCostRow? SelectionRecipeRow => selectionView?.RecipeRow;
    public UiPanel? SelectionPanel => selectionView?.Panel;
    public Label? SelectionTitleLabel => selectionView?.TitleLabel;
    public Label? SelectionDetailsLabel => selectionView?.DetailsLabel;
    public CursorMessageBox CursorMessage => cursorMessage;
    public NoticeLine Notice => notice;
    public UiPanel HqAlertPanel => hqAlertPanel;

    /// <summary>Instantiates the authored HUD (hud.tscn).</summary>
    public static ArenaHudController Instantiate()
    {
        return ResourceCache.Load<PackedScene>(ScenePath).Instantiate<ArenaHudController>();
    }

    public override void _Ready()
    {
        lastTicksUsec = Time.GetTicksUsec();

        buildBar.SetAvailableProvider(PlayerStockpileAmounts);
        buildBar.BuildingPicked += OnBuildButtonClicked;
        selectionView.RemovalBar.RefusedAtCursor += RefuseAtCursor;

        UiKit.AddTooltip(hudPauseButton, new TooltipContent
        {
            Title = "Pause",
            Hotkey = "Esc",
            Body = "Pause the match, restart or quit to the title."
        });
        UiKit.AddTooltip(hudControlsButton, new TooltipContent
        {
            Title = "Controls",
            Hotkey = ControlBindings.KeyLabel(ControlBindings.ToggleControls),
            Body = "Show all keys and mouse controls."
        });
    }

    public override void _ExitTree()
    {
        matchFlow = null;
        UnbindAll();
    }

    public override void _Process(double delta)
    {
        UpdateMatchTimer();

        ulong now = Time.GetTicksUsec();
        float unscaledDt = lastTicksUsec > 0 ? (float)((now - lastTicksUsec) / 1_000_000.0) : (float)delta;
        lastTicksUsec = now;

        if (hqAlertTimer > 0f)
        {
            hqAlertTimer -= Mathf.Clamp(unscaledDt, 0f, 0.25f);
            if (hqAlertTimer <= 0f && hqAlertPanel != null)
            {
                hqAlertPanel.Visible = false;
            }
        }

        if (selectionManager != null && (selectionManager.HasRobotSelection || selectionManager.HasBuildingSelection))
        {
            RefreshSelectionPanel();
        }
    }

    public void BindMatchFlow(MatchFlowController flow)
    {
        matchFlow = flow;
        UpdateMatchTimer();
    }

    private void UpdateMatchTimer()
    {
        int elapsedSeconds = (int)(matchFlow?.MatchElapsedSeconds ?? 0f);
        if (elapsedSeconds == displayedMatchSeconds)
        {
            return;
        }

        displayedMatchSeconds = elapsedSeconds;
        matchTimerText.Text = $"{elapsedSeconds / 60:00}:{elapsedSeconds % 60:00}";
    }

    public void BindMatch(MatchController match)
    {
        if (boundMatch == match)
        {
            return;
        }

        if (boundMatch != null)
        {
            boundMatch.HqDamaged -= HandleHqDamaged;
            boundMatch.MatchEnded -= HandleMatchEnded;
            boundMatch.SideDefeated -= HandleSideDefeated;
            boundMatch.CombatRobotStoppedWithNote -= HandleCombatRobotStopped;
        }

        boundMatch = match;
        if (boundMatch != null)
        {
            boundMatch.HqDamaged += HandleHqDamaged;
            boundMatch.MatchEnded += HandleMatchEnded;
            boundMatch.SideDefeated += HandleSideDefeated;
            boundMatch.CombatRobotStoppedWithNote += HandleCombatRobotStopped;
            if (boundMatch.HasMatchEnded)
            {
                HandleMatchEnded(boundMatch.Result);
            }
        }
    }

    public void BindSideState(SideState side)
    {
        if (playerSide != null)
        {
            playerSide.RobotCapChanged -= HandleRobotCapChanged;
        }

        playerSide = side;
        if (playerSide != null)
        {
            playerSide.RobotCapChanged += HandleRobotCapChanged;
            BindStockpile(playerSide.Stockpile);
        }

        stockpileBar?.Bind(playerSide, MaxRobots());
    }

    /// <summary>
    /// Shows the Spectator's HUD for <paramref name="match"/>: the side panel and fog switcher in
    /// place of the own Side's Stockpile bar and build bar.
    /// </summary>
    public void BindSpectating(MatchController match)
    {
        stockpileBar.Panel.Visible = false;
        buildBar.Panel.Visible = false;
        spectatorPanel.Bind(match);
    }

    /// <summary>A Defeated player switches to the Spectator's HUD; a later defeat may open more fog views.</summary>
    private void HandleSideDefeated(SideId side)
    {
        if (boundMatch != null && boundMatch.HoldsSeat && boundMatch.IsSpectating && !boundMatch.HasMatchEnded)
        {
            BindSpectating(boundMatch);
        }
    }

    /// <summary>Shows the playback bar when no human holds a Seat of <paramref name="match"/>; hides it otherwise.</summary>
    public void BindPlayback(MatchController match) => playbackBar.Bind(match);

    /// <summary>Adds the Replay controls (Restart, timeline) for <paramref name="player"/> to the playback bar.</summary>
    public void BindReplay(ReplayPlayer player) => playbackBar.BindReplay(player);

    public void BindStockpile(Stockpile stockpile)
    {
        if (playerStockpile != null)
        {
            playerStockpile.Changed -= HandleStockpileChanged;
        }

        playerStockpile = stockpile;
        if (playerStockpile != null)
        {
            playerStockpile.Changed += HandleStockpileChanged;
            HandleStockpileChanged(playerStockpile);
        }
    }

    public void BindSelection(SelectionManager selection)
    {
        if (selectionManager == selection)
        {
            return;
        }

        if (selectionManager != null)
        {
            selectionManager.SelectionChanged -= RefreshSelectionPanel;
        }

        selectionManager = selection;
        if (selectionManager != null)
        {
            selectionManager.SelectionChanged += RefreshSelectionPanel;
        }

        RefreshSelectionPanel();
    }

    public void BindInput(HumanPlayerInput input)
    {
        if (boundInput == input)
        {
            return;
        }

        if (boundInput != null)
        {
            boundInput.SelectionBoxUpdated -= ShowSelectionBox;
            boundInput.SelectionBoxHidden -= HideSelectionBox;
            boundInput.OrderRefused -= RefuseWithNotice;
            boundInput.OrderRefusedAtCursor -= RefuseAtCursor;
        }

        boundInput = input;
        if (boundInput != null)
        {
            boundInput.SelectionBoxUpdated += ShowSelectionBox;
            boundInput.SelectionBoxHidden += HideSelectionBox;
            boundInput.OrderRefused += RefuseWithNotice;
            boundInput.OrderRefusedAtCursor += RefuseAtCursor;
            BindSelection(boundInput.Selection);
            BindMinimapOrders();
            BindAutoRearmToggle();
        }

        idleFinder.Bind(boundMatch, boundInput);
    }

    public void BindPlacementController(BuildingPlacementController controller)
    {
        if (placementController == controller)
        {
            return;
        }

        if (placementController != null)
        {
            placementController.PlacementModeChanged -= HandlePlacementModeChanged;
            placementController.CursorMessageShown -= ShowCursorMessage;
            placementController.CursorMessageHidden -= HideCursorMessage;
            placementController.PlacementRefusedAtCursor -= RefuseAtCursor;
        }

        placementController = controller;
        if (placementController != null)
        {
            placementController.PlacementModeChanged += HandlePlacementModeChanged;
            placementController.CursorMessageShown += ShowCursorMessage;
            placementController.CursorMessageHidden += HideCursorMessage;
            placementController.PlacementRefusedAtCursor += RefuseAtCursor;
        }

        RefreshBuildMenuVisuals();
    }

    public void ShowHqUnderAttackAlert()
    {
        if (hqAlertPanel == null || hqAlertText == null)
        {
            return;
        }

        hqAlertText.Text = "HQ under attack!";
        hqAlertPanel.Visible = true;
        hqAlertTimer = hqAlertDurationSeconds;
        NexusClashAudio.PlayCue(this, AudioCue.Alert);
    }

    public void ShowSelectionBox(Vector2 startScreenPos, Vector2 currentScreenPos)
    {
        TooltipService.From(this)?.SetBlocked(TooltipService.BlockDragSelect, true);

        if (selectionBox == null)
        {
            return;
        }

        Vector2 min = new(Mathf.Min(startScreenPos.X, currentScreenPos.X), Mathf.Min(startScreenPos.Y, currentScreenPos.Y));
        Vector2 max = new(Mathf.Max(startScreenPos.X, currentScreenPos.X), Mathf.Max(startScreenPos.Y, currentScreenPos.Y));
        selectionBox.Visible = true;
        selectionBox.Position = min;
        selectionBox.Size = max - min;
    }

    public void HideSelectionBox()
    {
        if (TooltipService.From(this) is TooltipService tooltips)
        {
            tooltips.SetBlocked(TooltipService.BlockDragSelect, false);
        }

        if (selectionBox != null)
        {
            selectionBox.Visible = false;
        }
    }

    public void ShowCursorMessage(string message, Vector2 screenPos) => cursorMessage?.Show(message, screenPos);

    public void HideCursorMessage(bool immediate = false)
    {
        if (cursorMessage == null)
        {
            return;
        }

        if (immediate)
        {
            cursorMessage.HideNow();
        }
        else
        {
            cursorMessage.Hide();
        }
    }

    public void RefuseAtCursor(string message, Vector2 screenPos)
    {
        NexusClashAudio.PlayCue(this, AudioCue.Error);
        cursorMessage?.Flash(string.IsNullOrEmpty(message) ? "Cannot place here" : message, screenPos);
    }

    public void ShowNotice(string message) => notice?.Show(message);

    public void RefuseWithNotice(string message)
    {
        NexusClashAudio.PlayCue(this, AudioCue.Error);
        ShowNotice(message);
    }

    public void RefreshBuildMenuVisuals()
    {
        MatchController? match = boundMatch ?? MatchController.FindFor(this);
        MatchConfig? config = match?.Config;
        bool isPlacing = placementController != null && placementController.IsPlacing;
        BuildingType? activeType = isPlacing ? placementController!.ActiveBuildingType : null;

        buildBar?.Refresh(PlayerStockpileAmounts(), config, activeType);

        if (placementHint != null)
        {
            if (isPlacing)
            {
                placementHint.Show(placementController!.ActiveBuildingType, placementController!.MissingGoods);
            }
            else
            {
                placementHint.Hide();
            }
        }

        if (hqAlertPanel != null)
        {
            hqAlertPanel.OffsetTop = isPlacing ? HqAlertTop + 42f : HqAlertTop;
        }
    }

    private void UnbindAll()
    {
        if (boundMatch != null)
        {
            boundMatch.HqDamaged -= HandleHqDamaged;
            boundMatch.MatchEnded -= HandleMatchEnded;
            boundMatch.SideDefeated -= HandleSideDefeated;
            boundMatch.CombatRobotStoppedWithNote -= HandleCombatRobotStopped;
        }

        if (playerSide != null)
        {
            playerSide.RobotCapChanged -= HandleRobotCapChanged;
        }

        if (playerStockpile != null)
        {
            playerStockpile.Changed -= HandleStockpileChanged;
        }

        if (selectionManager != null)
        {
            selectionManager.SelectionChanged -= RefreshSelectionPanel;
        }

        if (boundInput != null)
        {
            boundInput.SelectionBoxUpdated -= ShowSelectionBox;
            boundInput.SelectionBoxHidden -= HideSelectionBox;
            boundInput.OrderRefused -= RefuseWithNotice;
            boundInput.OrderRefusedAtCursor -= RefuseAtCursor;
        }

        if (placementController != null)
        {
            placementController.PlacementModeChanged -= HandlePlacementModeChanged;
            placementController.CursorMessageShown -= ShowCursorMessage;
            placementController.CursorMessageHidden -= HideCursorMessage;
            placementController.PlacementRefusedAtCursor -= RefuseAtCursor;
        }
    }

    private void HandleHqDamaged(Building hq, int damage)
    {
        SideId? controlledSide = boundMatch != null ? boundMatch.ControlledSide : SideId.Cyan;
        if (hq != null && hq.Side == controlledSide)
        {
            ShowHqUnderAttackAlert();
        }
    }

    private void HandleMatchEnded(MatchResult outcome)
    {
        if (hqAlertPanel != null)
        {
            hqAlertPanel.Visible = false;
            hqAlertTimer = 0f;
        }

        if (MatchFlowController.Find(this) == null && matchResultPanel != null && matchResultText != null)
        {
            matchResultText.Text = outcome switch
            {
                MatchResult.Victory => "VICTORY  —  Enemy HQ Destroyed",
                MatchResult.Defeat => "DEFEAT  —  Player HQ Destroyed",
                MatchResult.Spectated when boundMatch != null => MatchStandings.WinnerLine(boundMatch.WinningSides).ToUpperInvariant(),
                MatchResult.Draw => "DRAW",
                _ => "MATCH INTERRUPTED"
            };
            matchResultPanel.Visible = true;
        }
    }

    private void HandleCombatRobotStopped(CombatRobotLogic combat, string note)
    {
        if (!GodotObject.IsInstanceValid(this))
        {
            return;
        }

        Robot? robot = combat?.GetParent<Robot>();
        SideId? controlledSide = boundMatch != null ? boundMatch.ControlledSide : SideId.Cyan;
        if (robot != null && robot.Side == controlledSide)
        {
            ShowNotice(note);
        }
    }

    private void HandleStockpileChanged(Stockpile stockpile)
    {
        stockpileBar?.Refresh();
        RefreshBuildMenuVisuals();
    }

    private void HandleRobotCapChanged(SideState side) => stockpileBar?.Refresh();

    private void HandlePlacementModeChanged(bool isPlacing, BuildingType activeType)
    {
        if (isPlacing)
        {
            TooltipService.From(this)?.SetBlocked(TooltipService.BlockPlacing, true);
        }
        else if (TooltipService.From(this) is TooltipService tooltips)
        {
            tooltips.SetBlocked(TooltipService.BlockPlacing, false);
        }

        RefreshBuildMenuVisuals();
    }

    private int MaxRobots()
    {
        MatchController? match = boundMatch ?? MatchController.FindFor(this);
        return match?.Config != null ? match.Config.MaxRobotsPerSide : MatchConfigSnapshot.GetDefault().MaxRobotsPerSide;
    }

    private GoodAmounts? PlayerStockpileAmounts() => playerStockpile?.Amounts;

    private void RefreshSelectionPanel()
    {
        if (selectionManager != null)
        {
            selectionView?.Refresh(selectionManager, playerSide, boundMatch ?? MatchController.FindFor(this));
        }
    }

    /// <summary>Connected to the top-left pause button in hud.tscn.</summary>
    public void OnHudPauseClicked()
    {
        MatchFlowController.Find(this)?.PauseMatch();
    }

    /// <summary>Connected to the top-left ? button in hud.tscn.</summary>
    public void OnHudControlsClicked()
    {
        ControlsOverlay.Ensure(GetParent()).Open();
    }

    private void OnBuildButtonClicked(BuildingType type)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        placementController?.BeginPlacement(type);
    }
}
