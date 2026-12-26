using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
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
using NexusClash.Simulation.Replays;

namespace NexusClash.Ui.Hud;

/// <summary>
/// The in-match HUD, authored in hud.tscn on its CanvasLayer: Stockpile bar, build bar,
/// placement hint, selection panel (with Conveyor Production building controls), minimap, playback bar,
/// cursor messages, notice line, HQ under attack alert, pause/? buttons, match timer, and selection box.
/// The script binds the match, side, selection and placement to the authored children.
/// </summary>
public sealed partial class ArenaHudController : CanvasLayer
{
    public const string ScenePath = "res://Game/Ui/Hud/hud.tscn";
    /// <summary>Where the HQ alert stands, 8 px under a Stockpile bar with one row of Goods.</summary>
    public const float HqAlertTop = 64f;
    private const float HqAlertGap = 8f;
    public const float DefaultHqAlertDuration = 3.2f;

    [Export] private float _hqAlertDurationSeconds = DefaultHqAlertDuration;
    [Export] private Control _hudRoot = null!;
    [Export] private StockpileBarView _stockpileBar = null!;
    [Export] private HBoxContainer _topLeftButtons = null!;
    [Export] private Control _matchTimer = null!;
    [Export] private Label _matchTimerText = null!;
    [Export] private BuildBarView _buildBar = null!;
    [Export] private PlacementHintChip _placementHint = null!;
    [Export] private SelectionPanelView _selectionView = null!;
    [Export] private MinimapView _minimapView = null!;
    [Export] private CursorMessageBox _cursorMessage = null!;
    [Export] private NoticeLine _notice = null!;
    [Export] private UiPanel _hqAlertPanel = null!;
    [Export] private Label _hqAlertText = null!;
    [Export] private UiButton _hudPauseButton = null!;
    [Export] private UiButton _hudControlsButton = null!;
    [Export] private UiPanel _matchResultPanel = null!;
    [Export] private Label _matchResultText = null!;
    [Export] private Panel _selectionBox = null!;
    [Export] private SpectatorPanelView _spectatorPanel = null!;
    [Export] private PlaybackBarView _playbackBar = null!;
    [Export] private IdleFinderView _idleFinder = null!;

    private MatchController? _boundMatch;
    private MatchFlowController? _matchFlow;
    private int _displayedMatchSeconds;
    private SideState? _playerSide;
    private SelectionManager? _selectionManager;
    private BuildingPlacementController? _placementController;
    private HumanPlayerInput? _boundInput;
    private float _hqAlertTimer;
    private ulong _lastTicksUsec;

    public Control HudRoot => _hudRoot;
    public StockpileBarView StockpileBar => _stockpileBar;
    public BuildBarView BuildBar => _buildBar;
    public PlacementHintChip PlacementHint => _placementHint;
    public HBoxContainer TopLeftButtons => _topLeftButtons;
    public UiButton PauseButton => _hudPauseButton;
    public UiButton ControlsButton => _hudControlsButton;
    public SelectionPanelView SelectionView => _selectionView;
    public SpectatorPanelView SpectatorPanel => _spectatorPanel;
    public PlaybackBarView PlaybackBar => _playbackBar;
    public IdleFinderView IdleFinder => _idleFinder;
    public MinimapView Minimap => _minimapView;
    public UiCostRow? SelectionRecipeRow => _selectionView?.RecipeRow;
    public UiPanel? SelectionPanel => _selectionView?.Panel;
    public Label? SelectionTitleLabel => _selectionView?.TitleLabel;
    public Label? SelectionDetailsLabel => _selectionView?.DetailsLabel;
    public CursorMessageBox CursorMessage => _cursorMessage;
    public NoticeLine Notice => _notice;
    public UiPanel HqAlertPanel => _hqAlertPanel;

    /// <summary>Instantiates the authored HUD (hud.tscn).</summary>
    public static ArenaHudController Instantiate()
    {
        return ResourceCache.Load<PackedScene>(ScenePath).Instantiate<ArenaHudController>();
    }

    public override void _Ready()
    {
        _lastTicksUsec = Time.GetTicksUsec();
        KeepRuleStatesClear();
        MakeRoomForMarket();
        MakeRoomForRivals();
        MakeRoomForDeals();
        MakeRoomForEffects();
        MakeRoomForPlacementHint();
        MakeRoomForHints();
        MakeRoomForAlarms();
        ListenForLines();
        _stockpileBar.Panel.Resized += PlaceUnderStockpileBar;

        _buildBar.SetAvailableProvider(PlayerStockpileAmounts);
        _buildBar.BuildingPicked += OnBuildButtonClicked;
        _selectionView.BuildBar = _buildBar;
        _selectionView.RemovalBar.RefusedAtCursor += RefuseAtCursor;
        _selectionView.CardBar.MoveAsked += building => _placementController?.BeginMove(building);

        UiKit.AddTooltip(_hudPauseButton, new TooltipContent
        {
            Title = "Pause",
            Hotkey = "Esc",
            Body = "Pause the match, restart or quit to the title."
        });
        UiKit.AddTooltip(_hudControlsButton, new TooltipContent
        {
            Title = "Controls",
            Hotkey = ControlBindings.KeyLabel(ControlBindings.ToggleControls),
            Body = "Show all keys and mouse controls."
        });
    }

    public override void _ExitTree()
    {
        _matchFlow = null;
        UnbindAll();
    }

    public override void _Process(double delta)
    {
        UpdateMatchTimer();
        RefreshGoods();
        RefreshPlacementSpot();

        ulong now = Time.GetTicksUsec();
        float unscaledDt = _lastTicksUsec > 0 ? (float)((now - _lastTicksUsec) / 1_000_000.0) : (float)delta;
        _lastTicksUsec = now;

        if (_hqAlertTimer > 0f)
        {
            _hqAlertTimer -= Mathf.Clamp(unscaledDt, 0f, 0.25f);
            if (_hqAlertTimer <= 0f && _hqAlertPanel != null)
            {
                _hqAlertPanel.Visible = false;
            }
        }

        if (_selectionManager != null && (_selectionManager.HasUnitSelection || _selectionManager.HasBuildingSelection))
        {
            RefreshSelectionPanel();
        }

        RefreshCrewHint();
    }

    public void BindMatchFlow(MatchFlowController flow)
    {
        _matchFlow = flow;
        UpdateMatchTimer();
    }

    private void UpdateMatchTimer()
    {
        int elapsedSeconds = (int)(_matchFlow?.MatchElapsedSeconds ?? 0f);
        if (elapsedSeconds == _displayedMatchSeconds)
        {
            return;
        }

        _displayedMatchSeconds = elapsedSeconds;
        _matchTimerText.Text = $"{elapsedSeconds / 60:00}:{elapsedSeconds % 60:00}";
    }

    public void BindMatch(MatchController match)
    {
        if (_boundMatch == match)
        {
            return;
        }

        if (_boundMatch != null)
        {
            _boundMatch.HqDamaged -= HandleHqDamaged;
            _boundMatch.MatchEnded -= HandleMatchEnded;
            _boundMatch.SideDefeated -= HandleSideDefeated;
            _boundMatch.CombatUnitStoppedWithNote -= HandleCombatUnitStopped;
        }

        _boundMatch = match;
        _ruleStates.Bind(match);
        BindMarket(match);
        _rivals.Bind(match);
        BindFences(match);
        BindCardNews(match);
        BindAuctionNews(match);
        _effects.Bind(match);
        _deals.Bind(match);
        _theftNotice.Bind(match);
        BindBuyouts(match);
        BindHints(match);
        BindReasons(match);
        _flow.Bind(match);
        if (_boundMatch != null)
        {
            _boundMatch.HqDamaged += HandleHqDamaged;
            _boundMatch.MatchEnded += HandleMatchEnded;
            _boundMatch.SideDefeated += HandleSideDefeated;
            _boundMatch.CombatUnitStoppedWithNote += HandleCombatUnitStopped;
            if (_boundMatch.HasMatchEnded)
            {
                HandleMatchEnded(_boundMatch.Result);
            }
        }
    }

    public void BindSideState(SideState side)
    {
        if (_playerSide != null)
        {
            _playerSide.UnitCapChanged -= HandleUnitCapChanged;
        }

        _playerSide = side;
        if (_playerSide != null)
        {
            _playerSide.UnitCapChanged += HandleUnitCapChanged;
        }

        _shownGoods = null;
        _stockpileBar?.Bind(_playerSide, GoodsMatch());
        _power.Bind(GoodsMatch(), _playerSide?.Side);
        RefreshGoods();
        RefreshBuildMenuVisuals();
    }

    /// <summary>
    /// Shows the Spectator's HUD for <paramref name="match"/>: the side panel and fog switcher in
    /// place of the own Side's Stockpile bar and build bar.
    /// </summary>
    public void BindSpectating(MatchController match)
    {
        _stockpileBar.Panel.Visible = false;
        _power.Bind(null, null);
        _buildBar.Panel.Visible = false;
        _spectatorPanel.Bind(match);
    }

    /// <summary>A Defeated player switches to the Spectator's HUD; a later defeat may open more fog views.</summary>
    private void HandleSideDefeated(SideId side)
    {
        if (_boundMatch != null && _boundMatch.HoldsSeat && _boundMatch.IsSpectating && !_boundMatch.HasMatchEnded)
        {
            BindSpectating(_boundMatch);
        }
    }

    /// <summary>Shows the playback bar when no human holds a Seat of <paramref name="match"/>; hides it otherwise.</summary>
    public void BindPlayback(MatchController match) => _playbackBar.Bind(match);

    /// <summary>Adds the Replay controls (Restart, timeline) for <paramref name="player"/> to the playback bar.</summary>
    public void BindReplay(ReplayPlayer player) => _playbackBar.BindReplay(player);

    public void BindSelection(SelectionManager selection)
    {
        if (_selectionManager == selection)
        {
            return;
        }

        if (_selectionManager != null)
        {
            _selectionManager.SelectionChanged -= RefreshSelectionPanel;
        }

        _selectionManager = selection;
        if (_selectionManager != null)
        {
            _selectionManager.SelectionChanged += RefreshSelectionPanel;
        }

        RefreshSelectionPanel();
    }

    public void BindInput(HumanPlayerInput input)
    {
        if (_boundInput == input)
        {
            return;
        }

        if (_boundInput != null)
        {
            _boundInput.SelectionBoxUpdated -= ShowSelectionBox;
            _boundInput.SelectionBoxHidden -= HideSelectionBox;
            _boundInput.BuildPageOpened -= _buildBar.ShowPage;
            _boundInput.OrderRefused -= RefuseWithNotice;
            _boundInput.OrderRefusedAtCursor -= RefuseAtCursor;
            UnbindRetrainJobs();
            UnbindHero();
            UnbindSchemes();
        }

        _boundInput = input;
        if (_boundInput != null)
        {
            _boundInput.SelectionBoxUpdated += ShowSelectionBox;
            _boundInput.SelectionBoxHidden += HideSelectionBox;
            _boundInput.BuildPageOpened += _buildBar.ShowPage;
            _boundInput.OrderRefused += RefuseWithNotice;
            _boundInput.OrderRefusedAtCursor += RefuseAtCursor;
            BindSelection(_boundInput.Selection);
            BindMinimapOrders();
            BindAutoRearmToggle();
            BindCrewReleases();
            BindRetrainJobs();
            BindHero();
            BindSchemes();
        }

        _idleFinder.Bind(_boundMatch, _boundInput);
    }

    public void BindPlacementController(BuildingPlacementController controller)
    {
        if (_placementController == controller)
        {
            return;
        }

        if (_placementController != null)
        {
            _placementController.PlacementModeChanged -= HandlePlacementModeChanged;
            _placementController.CursorMessageShown -= ShowCursorMessage;
            _placementController.CursorMessageHidden -= HideCursorMessage;
            _placementController.PlacementRefusedAtCursor -= RefuseAtCursor;
        }

        _placementController = controller;
        if (_placementController != null)
        {
            _placementController.PlacementModeChanged += HandlePlacementModeChanged;
            _placementController.CursorMessageShown += ShowCursorMessage;
            _placementController.CursorMessageHidden += HideCursorMessage;
            _placementController.PlacementRefusedAtCursor += RefuseAtCursor;
        }

        RefreshBuildMenuVisuals();
    }

    public void ShowHqUnderAttackAlert()
    {
        if (_hqAlertPanel == null || _hqAlertText == null)
        {
            return;
        }

        _hqAlertText.Text = "HQ under attack!";
        _hqAlertPanel.Visible = true;
        _hqAlertTimer = _hqAlertDurationSeconds;
        NexusClashAudio.PlayCue(this, AudioCue.Alert);
    }

    public void ShowSelectionBox(Vector2 startScreenPos, Vector2 currentScreenPos)
    {
        TooltipService.From(this)?.SetBlocked(TooltipService.BlockDragSelect, true);

        if (_selectionBox == null)
        {
            return;
        }

        Vector2 min = new(Mathf.Min(startScreenPos.X, currentScreenPos.X), Mathf.Min(startScreenPos.Y, currentScreenPos.Y));
        Vector2 max = new(Mathf.Max(startScreenPos.X, currentScreenPos.X), Mathf.Max(startScreenPos.Y, currentScreenPos.Y));
        _selectionBox.Visible = true;
        _selectionBox.Position = min;
        _selectionBox.Size = max - min;
    }

    public void HideSelectionBox()
    {
        if (TooltipService.From(this) is TooltipService tooltips)
        {
            tooltips.SetBlocked(TooltipService.BlockDragSelect, false);
        }

        if (_selectionBox != null)
        {
            _selectionBox.Visible = false;
        }
    }

    public void ShowCursorMessage(string message, Vector2 screenPos) => _cursorMessage?.Show(message, screenPos);

    public void HideCursorMessage(bool immediate = false)
    {
        if (_cursorMessage == null)
        {
            return;
        }

        if (immediate)
        {
            _cursorMessage.HideNow();
        }
        else
        {
            _cursorMessage.Hide();
        }
    }

    public void RefuseAtCursor(string message, Vector2 screenPos)
    {
        NexusClashAudio.PlayCue(this, AudioCue.Error);
        _cursorMessage?.FlashBriefly(string.IsNullOrEmpty(message) ? "Cannot place here" : message, screenPos);
    }

    public void ShowNotice(string message) => _notice?.Show(message);

    public void RefuseWithNotice(string message)
    {
        NexusClashAudio.PlayCue(this, AudioCue.Error);
        ShowNotice(message);
    }

    public void RefreshBuildMenuVisuals()
    {
        MatchController? match = _boundMatch ?? MatchController.FindFor(this);
        MatchConfig? config = match?.Config;
        bool isPlacing = _placementController != null && _placementController.IsPlacing;
        DefinitionId? activeType = isPlacing && !_placementController!.IsMoving ? _placementController!.ActiveBuildingType : null;

        _buildBar?.Refresh(PlayerStockpileAmounts(), config, activeType, _playerSide?.Side ?? SideId.Cyan);

        if (_placementHint != null)
        {
            if (_placementController is { IsDrawingRoad: true, CartToolText.Length: > 0 })
            {
                _placementHint.ShowCartTool(RoadTools.ShownAs(_placementController.ActiveBuildingType, config)?.DisplayName ?? string.Empty, _placementController.CartToolText, _shownSpot = PlacementSpotText());
            }
            else if (_placementController is { IsDrawingRoad: true })
            {
                _placementHint.ShowRoad(RoadTools.ShownAs(_placementController.ActiveBuildingType, config)?.DisplayName ?? string.Empty, _placementController.MissingGoods, _shownSpot = PlacementSpotText());
            }
            else if (isPlacing)
            {
                _placementHint.Show(_placementController!.ActiveBuildingType, _placementController!.MissingGoods, config,
                    config == null || _placementController!.IsMoving ? string.Empty : match!.DescribePurchase(config.GetBuildingCost(_placementController!.ActiveBuildingType)),
                    _shownSpot = PlacementSpotText(),
                    _placementController!.SetsStake, _placementController!.FreightText, _placementController!.IsMoving);
            }
            else
            {
                _placementHint.Hide();
            }
        }

        PlaceUnderStockpileBar();
    }

    private void UnbindAll()
    {
        BindBuyouts(null);
        BindHints(null);
        BindReasons(null);
        _flow.Bind(null);
        if (_boundMatch != null)
        {
            _boundMatch.HqDamaged -= HandleHqDamaged;
            _boundMatch.MatchEnded -= HandleMatchEnded;
            _boundMatch.SideDefeated -= HandleSideDefeated;
            _boundMatch.CombatUnitStoppedWithNote -= HandleCombatUnitStopped;
        }

        if (_playerSide != null)
        {
            _playerSide.UnitCapChanged -= HandleUnitCapChanged;
        }

        if (_selectionManager != null)
        {
            _selectionManager.SelectionChanged -= RefreshSelectionPanel;
        }

        if (_boundInput != null)
        {
            _boundInput.SelectionBoxUpdated -= ShowSelectionBox;
            _boundInput.SelectionBoxHidden -= HideSelectionBox;
            _boundInput.OrderRefused -= RefuseWithNotice;
            _boundInput.OrderRefusedAtCursor -= RefuseAtCursor;
            UnbindRetrainJobs();
            UnbindHero();
        }

        if (_placementController != null)
        {
            _placementController.PlacementModeChanged -= HandlePlacementModeChanged;
            _placementController.CursorMessageShown -= ShowCursorMessage;
            _placementController.CursorMessageHidden -= HideCursorMessage;
            _placementController.PlacementRefusedAtCursor -= RefuseAtCursor;
        }
    }

    private void HandleHqDamaged(SideId side, NexusClash.Simulation.Matches.EntityId hq, int damage)
    {
        if (_boundMatch?.Controls(side) ?? side == SideId.Cyan)
        {
            ShowHqUnderAttackAlert();
        }
    }

    private void HandleMatchEnded(MatchResult outcome)
    {
        if (_hqAlertPanel != null)
        {
            _hqAlertPanel.Visible = false;
            _hqAlertTimer = 0f;
        }

        if (MatchFlowController.Find(this) == null && _matchResultPanel != null && _matchResultText != null)
        {
            _matchResultText.Text = outcome switch
            {
                MatchResult.Victory => "VICTORY  —  Enemy HQ Destroyed",
                MatchResult.Defeat => "DEFEAT  —  Player HQ Destroyed",
                MatchResult.Spectated when _boundMatch != null => MatchStandings.WinnerLine(_boundMatch.WinningSides).ToUpperInvariant(),
                MatchResult.Draw => "DRAW",
                _ => "MATCH INTERRUPTED"
            };
            _matchResultPanel.Visible = true;
        }
    }

    private void HandleCombatUnitStopped(CombatUnitLogic combat, string note)
    {
        if (!GodotObject.IsInstanceValid(this))
        {
            return;
        }

        Unit? unit = combat?.GetParent<Unit>();
        if (unit != null && (_boundMatch?.Controls(unit.Side) ?? unit.Side == SideId.Cyan))
        {
            ShowNotice(note);
        }
    }

    private void HandleUnitCapChanged(SideState side) => _stockpileBar?.Refresh();

    private void HandlePlacementModeChanged(bool isPlacing, DefinitionId activeType)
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

    private void RefreshSelectionPanel()
    {
        if (_selectionManager != null)
        {
            _selectionView?.Refresh(_selectionManager, _playerSide, _boundMatch ?? MatchController.FindFor(this));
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

    private void OnBuildButtonClicked(DefinitionId type)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _placementController?.BeginPlacement(type);
    }
}
