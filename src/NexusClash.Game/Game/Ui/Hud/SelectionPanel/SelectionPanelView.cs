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
using NexusClash.Ui.Hud.FactoryPanel;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The bottom-right selection panel ("SelectionPanel"), authored in selection_panel.tscn:
/// title and activity line, HP / Cargo / Magazine bars, unit-type groups and per-Unit tiles for multi-selection,
/// automatic factory recipe/progress/pause, and the Conveyor ProductionBuildingPanelView.
/// The script binds the selection to the authored sections and sizes the panel to them.
/// </summary>
public sealed partial class SelectionPanelView : Node
{
    public const float PanelWidth = 370f;
    public const float ScreenMargin = 14f;

    [Export] private UiPanel _panel = null!;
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
    [Export] private BuildingRemovalBar _removalBar = null!;

    private readonly Dictionary<DefinitionId, UnitCountTile> _groups = [];
    private UnitCatalog? _shownUnits;

    private SelectionManager _selection = null!;
    private SideState? _side;
    private MatchController? _match;

    public UiPanel Panel => _panel;
    public Label TitleLabel => _titleText;
    public Label DetailsLabel => _detailsText;
    public UiCostRow RecipeRow => _recipeRow;
    public UiBarRow HpBar => _hpBar;
    public UiBarRow CargoBar => _cargoBar;
    public UiBarRow MagazineBar => _magazineBar;
    public bool IsVisible => GodotObject.IsInstanceValid(_panel) && _panel.Visible;
    public ProductionBuildingPanelView FactoryPanel => _factoryPanel;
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
            UiKit.AddTooltip(tile.Button, new TooltipContent { Title = $"{unit.DisplayName}s", Body = "Click to select only these." });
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
        _panel.RefitToContent();
        Vector2 sz = _panel.Size;
        _panel.OffsetLeft = -(ScreenMargin + sz.X);
        _panel.OffsetRight = -ScreenMargin;
        _panel.OffsetTop = -(ScreenMargin + sz.Y);
        _panel.OffsetBottom = -ScreenMargin;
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
