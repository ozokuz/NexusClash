using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Production;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Hud.FactoryPanel;
using NexusClash.Ui.Hud.Reasons;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The selection panel above the right end of the Build bar ("SelectionPanel"), authored in selection_panel.tscn:
/// title and activity line, HP / Cargo / Magazine bars, unit-type groups and per-Unit tiles for multi-selection,
/// automatic factory recipe/progress/pause, and the Conveyor ProductionBuildingPanelView.
/// The script binds the selection to the authored sections and sizes the panel to them;
/// when they need more height than there is between the top strip and the Build bar, they scroll below the title.
/// </summary>
public sealed partial class SelectionPanelView : Node
{
    public const float PanelWidth = 370f;
    public const float ScreenMargin = 14f;

    /// <summary>The height at the top of the screen that the match timer and Stockpile bar take.</summary>
    private const float ReservedTop = 62f;
    private const float BuildBarGap = 8f;

    [Export] private UiPanel _panel = null!;
    [Export] private ScrollContainer _scroll = null!;
    [Export] private Control _sections = null!;
    [Export] private Label _titleText = null!;
    [Export] private Label _detailsText = null!;

    [Export] private HBoxContainer _recipeRoot = null!;
    [Export] private UiCostRow _recipeRow = null!;
    [Export] private Label _recipeTime = null!;

    [Export] private UiBarRow _hpBar = null!;
    [Export] private UiBarRow _cargoBar = null!;
    [Export] private UiBarRow _magazineBar = null!;

    [Export] private GridContainer _groupsRoot = null!;
    [Export] private PackedScene _groupScene = null!;

    [Export] private VBoxContainer _autoFactoryRoot = null!;
    [Export] private UiBarRow _autoProgressBar = null!;
    [Export] private UiButton _autoPauseButton = null!;

    [Export] private ProductionBuildingPanelView _factoryPanel = null!;
    [Export] private RecipeList _recipeList = null!;
    [Export] private CrankBar _crankBar = null!;
    [Export] private LandBar _landBar = null!;
    [Export] private NeighbourhoodBar _neighbourhoodBar = null!;
    [Export] private CardBar _cardBar = null!;
    [Export] private CoverBar _coverBar = null!;
    [Export] private PaidArrivalBar _paidArrivalBar = null!;
    [Export] private StoreBar _storeBar = null!;
    [Export] private HaulingBar _haulingBar = null!;
    [Export] private LinesBar _linesBar = null!;
    [Export] private PowerBar _powerBar = null!;
    [Export] private WorkshopBar _workshopBar = null!;
    [Export] private TierBar _tierBar = null!;
    [Export] private HomeBar _homeBar = null!;
    [Export] private CommonsBar _commonsBar = null!;
    [Export] private PostBar _postBar = null!;
    [Export] private MarketPostBar _marketPostBar = null!;
    [Export] private StudyBar _studyBar = null!;
    [Export] private KnowHowBar _knowHowBar = null!;
    [Export] private SettlementBar _settlementBar = null!;
    [Export] private SettlementBar _statecraftBar = null!;
    [Export] private LearningBar _learningBar = null!;
    [Export] private BatteryBar _batteryBar = null!;
    [Export] private AirBar _airBar = null!;
    [Export] private WarmthBar _warmthBar = null!;
    [Export] private ReasonBar _reasonBar = null!;
    [Export] private BuildingRemovalBar _removalBar = null!;

    private readonly Dictionary<DefinitionId, UnitCountTile> _groups = [];
    private UnitCatalog? _shownUnits;

    private SelectionManager _selection = null!;
    private SideState? _side;
    private MatchController? _match;

    /// <summary>The Build bar the panel stays above while that shows; without one it sits at the screen's edge.</summary>
    public BuildBarView? BuildBar { get; set; }

    /// <summary>How far down from the top edge something stands that the panel must not grow over.</summary>
    public float TopRoom { get; set; }

    public UiPanel Panel => _panel;
    public Label TitleLabel => _titleText;
    public Label DetailsLabel => _detailsText;
    public UiCostRow RecipeRow => _recipeRow;
    public UiBarRow HpBar => _hpBar;
    public UiBarRow CargoBar => _cargoBar;
    public UiBarRow MagazineBar => _magazineBar;
    public bool IsVisible => GodotObject.IsInstanceValid(_panel) && _panel.Visible;
    public ProductionBuildingPanelView FactoryPanel => _factoryPanel;
    public RecipeList RecipeList => _recipeList;
    public CrankBar CrankBar => _crankBar;
    public LandBar LandBar => _landBar;
    public NeighbourhoodBar NeighbourhoodBar => _neighbourhoodBar;
    public CardBar CardBar => _cardBar;
    public CoverBar CoverBar => _coverBar;
    public PaidArrivalBar PaidArrivalBar => _paidArrivalBar;
    public StoreBar StoreBar => _storeBar;
    public HaulingBar HaulingBar => _haulingBar;
    public LinesBar LinesBar => _linesBar;
    public PowerBar PowerBar => _powerBar;
    public WorkshopBar WorkshopBar => _workshopBar;
    public TierBar TierBar => _tierBar;
    public HomeBar HomeBar => _homeBar;
    public CommonsBar CommonsBar => _commonsBar;
    public PostBar PostBar => _postBar;
    public MarketPostBar MarketPostBar => _marketPostBar;
    public StudyBar StudyBar => _studyBar;
    public KnowHowBar KnowHowBar => _knowHowBar;
    public SettlementBar SettlementBar => _settlementBar;

    /// <summary>What Sides do about each other: its buttons and what it says.</summary>
    public SettlementBar StatecraftBar => _statecraftBar;
    public LearningBar LearningBar => _learningBar;
    public BatteryBar BatteryBar => _batteryBar;
    public AirBar AirBar => _airBar;
    public WarmthBar WarmthBar => _warmthBar;
    public ReasonBar ReasonBar => _reasonBar;
    public BuildingRemovalBar RemovalBar => _removalBar;

    public UiButton GroupButton(DefinitionId type) => _groups[type].Button;
    public string GroupCountText(DefinitionId type) => _groups[type].CountText;
    public bool IsGroupsShown => _groupsRoot.Visible;
    public bool IsAutoFactoryShown => _autoFactoryRoot.Visible;
    public UiButton AutoFactoryPauseButton => _autoPauseButton;

    public override void _Ready()
    {
        _recipeRow.SetCost(default);
        _unitTiles.TileClicked += OnUnitTileClicked;
    }

    /// <summary>Gives each Unit of <paramref name="units"/> its group tile, in catalogue order.</summary>
    private void ShowGroupsOf(UnitCatalog units)
    {
        if (ReferenceEquals(_shownUnits, units))
        {
            return;
        }

        _shownUnits = units;
        foreach (UnitCountTile old in _groups.Values)
        {
            _groupsRoot.RemoveChild(old.Button);
            old.Button.QueueFree();
        }

        _groups.Clear();
        foreach (UnitDefinition unit in units.All)
        {
            var tile = UnitCountTile.Create(_groupScene, _groupsRoot, "Group", unit);
            UiKit.AddTooltip(tile.Button, new TooltipContent { Title = unit.IsHero ? unit.DisplayName : $"{unit.DisplayName}s", Body = "Click to select only these." });
            tile.Picked += OnGroupPicked;
            _groups[unit.DefinitionId] = tile;
        }
    }

    private void OnGroupPicked(string unitId) => OnGroupClicked(new DefinitionId(unitId));

    public void Hide()
    {
        if (_panel.Visible)
        {
            _panel.Visible = false;
        }
    }

    /// <summary>
    /// Shows the info card of the selection. <paramref name="playerSide"/> is the Side the local player
    /// controls; without one (a Spectator) every card is read-only.
    /// </summary>
    public void Refresh(SelectionManager selectionManager, SideState? playerSide, MatchController? matchController)
    {
        _selection = selectionManager;
        _side = playerSide;
        _match = matchController ?? MatchController.FindFor(this);

        if (_selection == null || (!_selection.HasUnitSelection && !_selection.HasBuildingSelection))
        {
            Hide();
            return;
        }

        // Every card draws from the local viewer's match view: a Host, a LAN Guest and a Replay alike.
        if (_match?.LastView is MatchView view)
        {
            RefreshFromView(view);
        }
        else
        {
            Hide();
        }
    }

    private void RefitAndAnchor()
    {
        float bottom = BuildBar is { Panel.Visible: true } bar ? bar.TopEdge + BuildBarGap : ScreenMargin;
        float fixedHeight = _panel.GetCombinedMinimumSize().Y - _scroll.GetCombinedMinimumSize().Y;
        float room = _panel.GetViewportRect().Size.Y - Mathf.Max(ReservedTop, TopRoom) - bottom - fixedHeight;
        float needed = _sections.GetCombinedMinimumSize().Y;

        // While the panel grows, a scroll bar would narrow the text, which could then wrap once more and keep the bar there.
        _scroll.VerticalScrollMode = needed > room ? ScrollContainer.ScrollMode.Auto : ScrollContainer.ScrollMode.Disabled;
        _scroll.CustomMinimumSize = new Vector2(0f, Mathf.Max(0f, Mathf.Min(needed, room)));
        _panel.RefitToContent();
        Vector2 sz = _panel.Size;
        _panel.OffsetLeft = -(ScreenMargin + sz.X);
        _panel.OffsetRight = -ScreenMargin;
        _panel.OffsetTop = -(bottom + sz.Y);
        _panel.OffsetBottom = -bottom;
    }

    private void Show()
    {
        if (!_panel.Visible)
        {
            _panel.Visible = true;
        }
    }

    private void ResetSections(bool hp, bool cargo, bool magazine, bool groups, bool autoFactory, bool productionBuilding, bool recipe, bool details)
    {
        UiKit.SetActive(_hpBar, hp);
        UiKit.SetActive(_cargoBar, cargo);
        UiKit.SetActive(_magazineBar, magazine);
        UiKit.SetActive(_groupsRoot, groups);
        UiKit.SetActive(_unitTiles, groups);
        UiKit.SetActive(_autoFactoryRoot, autoFactory);
        UiKit.SetActive(_recipeRoot, recipe);
        UiKit.SetActive(_detailsText, details);
        _factoryPanel.SetShown(productionBuilding);
    }

    private void SetGroup(UnitCountTile group, int count)
    {
        UiKit.SetActive(group.Button, count > 0);
        group.SetCount($"×{count}");
    }

    private void SetHp(int hp, int maxHp)
    {
        _hpBar.Set(maxHp > 0 ? hp / (float)maxHp : 0f, $"{hp}/{maxHp}", UiStyles.BarFillGreen);
    }

    private void RefreshNow()
    {
        if (_selection != null)
        {
            Refresh(_selection, _side, _match);
        }
    }

    /// <summary>Connected to the automatic factory's pause button in selection_panel.tscn.</summary>
    public void OnAutoFactoryPauseClicked()
    {
        SideId? controlledSide = _match != null ? _match.ControlledSide : SideId.Cyan;
        Building? selected = _selection != null ? _selection.SelectedBuilding : null;
        if (selected == null || !selected.IsOperational || selected.Side != controlledSide)
        {
            return;
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);

        selected.AutomaticFactory?.TogglePaused();
        RefreshNow();
    }

    private void OnGroupClicked(DefinitionId type)
    {
        if (_selection == null)
        {
            return;
        }

        List<EntityId> ids = SelectedIdsOf(type);
        if (ids.Count == 0)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _selection.KeepOnly(ids);
        RefreshNow();
    }

    private GoodAmounts? StockpileAmounts()
    {
        return _side != null ? _match?.LastView?.SideOf(_side.Side)?.Goods : null;
    }
}
