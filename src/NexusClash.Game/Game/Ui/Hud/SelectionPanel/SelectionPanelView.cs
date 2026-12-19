using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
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
/// title and activity line, HP / Cargo / Magazine bars, robot-type groups and per-Robot tiles for multi-selection,
/// automatic factory recipe/progress/pause, and the Conveyor RobotFactoryPanelView.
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

    [Export] private HBoxContainer _groupsRoot = null!;
    [Export] private UiButton _workerGroupButton = null!;
    [Export] private UiButton _combatGroupButton = null!;
    [Export] private Label _workerGroupCount = null!;
    [Export] private Label _combatGroupCount = null!;
    [Export] private TextureRect _workerGroupIcon = null!;
    [Export] private TextureRect _combatGroupIcon = null!;

    [Export] private VBoxContainer _autoFactoryRoot = null!;
    [Export] private UiBarRow _autoProgressBar = null!;
    [Export] private UiButton _autoPauseButton = null!;

    [Export] private RobotFactoryPanelView _factoryPanel = null!;
    [Export] private BuildingRemovalBar _removalBar = null!;

    private readonly Dictionary<RobotType, UiButton> _groupButtons = new();
    private readonly Dictionary<RobotType, Label> _groupCounts = new();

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
    public RobotFactoryPanelView FactoryPanel => _factoryPanel;
    public BuildingRemovalBar RemovalBar => _removalBar;

    public UiButton GroupButton(RobotType type) => _groupButtons[type];
    public string GroupCountText(RobotType type) => _groupCounts[type].Text;
    public bool IsGroupsShown => _groupsRoot.Visible;
    public bool IsAutoFactoryShown => _autoFactoryRoot.Visible;
    public UiButton AutoFactoryPauseButton => _autoPauseButton;

    public override void _Ready()
    {
        _recipeRow.SetCost(default);
        _magazineBar.SetIcon(UiIcons.Good(GoodType.Ammo), Colors.White);
        BindGroup(RobotType.Worker, _workerGroupButton, _workerGroupCount, _workerGroupIcon);
        BindGroup(RobotType.CombatRobot, _combatGroupButton, _combatGroupCount, _combatGroupIcon);
        _robotTiles.TileClicked += OnRobotTileClicked;
    }

    private void BindGroup(RobotType type, UiButton tile, Label count, TextureRect icon)
    {
        icon.Texture = UiIcons.Robot(type);
        string plural = BuildingCatalog.GetRobotDisplayName(type) + "s";
        UiKit.AddTooltip(tile, new TooltipContent { Title = plural, Body = "Click to select only these." });
        _groupButtons[type] = tile;
        _groupCounts[type] = count;
    }

    /// <summary>Connected to the Worker group tile in selection_panel.tscn.</summary>
    public void OnWorkerGroupPressed() => OnGroupClicked(RobotType.Worker);

    /// <summary>Connected to the Combat robot group tile in selection_panel.tscn.</summary>
    public void OnCombatGroupPressed() => OnGroupClicked(RobotType.CombatRobot);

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

        if (_selection == null || (!_selection.HasRobotSelection && !_selection.HasBuildingSelection))
        {
            Hide();
            return;
        }

        if (_match?.LastView is MatchView view)
        {
            RefreshFromView(view);
            return;
        }

        // A LAN Guest has no view yet: its card reads the proxy nodes.

        if (_selection.HasBuildingSelection)
        {
            Building? building = _selection.SelectedBuilding;
            if (building == null || !building.IsAlive)
            {
                Hide();
                return;
            }

            Show();
            RefreshAutoRearmButton(null, null);
            ShowBuilding(building);
            _removalBar.Refresh(building, _side != null && _match != null && building.Side == _match.ControlledSide, _match);
            RefitAndAnchor();
            return;
        }

        _removalBar.Clear();
        IReadOnlyList<Robot> robots = _selection.SelectedRobots;
        if (robots.Count == 1)
        {
            Robot single = robots[0];
            if (single == null || !single.IsAlive)
            {
                Hide();
                return;
            }

            Show();
            RefreshAutoRearmButton(robots, null);
            ShowRobot(single);
            RefitAndAnchor();
            return;
        }

        Show();
        RefreshAutoRearmButton(robots, null);
        ShowRobotGroups(robots);
        RefitAndAnchor();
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

    private void ResetSections(bool hp, bool cargo, bool magazine, bool groups, bool autoFactory, bool robotFactory, bool recipe, bool details)
    {
        UiKit.SetActive(_hpBar, hp);
        UiKit.SetActive(_cargoBar, cargo);
        UiKit.SetActive(_magazineBar, magazine);
        UiKit.SetActive(_groupsRoot, groups);
        UiKit.SetActive(_robotTiles, groups);
        UiKit.SetActive(_autoFactoryRoot, autoFactory);
        UiKit.SetActive(_recipeRoot, recipe);
        UiKit.SetActive(_detailsText, details);
        _factoryPanel.SetShown(robotFactory);
    }

    private void ShowBuilding(Building building)
    {
        SetHp(building.CurrentHp, building.MaxHp);

        if (building.IsUnderConstruction)
        {
            ResetSections(true, false, false, false, false, false, false, true);
            UiKit.SetText(_titleText, $"{building.DisplayName} (Constructing)");
            int pct = Mathf.RoundToInt(building.ConstructionProgress * 100f);
            int builders = building.ActiveBuilderCount;
            if (builders <= 0)
            {
                UiKit.SetText(_detailsText, pct > 0 ? $"Waiting for Worker  •  {pct}%" : "Waiting for Worker");
            }
            else
            {
                string workerLabel = builders == 1 ? "1 Worker" : $"{builders} Workers";
                UiKit.SetText(_detailsText, $"Constructing {pct}% ({building.EffectiveConstructionRemainingSeconds:0.0}s left)  •  {workerLabel}");
            }
            return;
        }

        UiKit.SetText(_titleText, building.DisplayName);

        SideId? controlledSide = _side == null ? null : _match != null ? _match.ControlledSide : _side.Side;
        if (building.IsRobotFactory && building.RobotFactory != null && _side != null && building.Side == controlledSide)
        {
            ResetSections(true, false, false, false, false, true, false, false);
            _factoryPanel.Refresh(building.RobotFactory, _side, _match);
            return;
        }

        if (building.IsAutomaticFactory && building.AutomaticFactory != null && building.Side == controlledSide)
        {
            AutomaticFactory factory = building.AutomaticFactory;
            bool hasRecipe = factory.TryGetRecipe(out FactoryRecipeTuning recipe);
            ResetSections(true, false, false, false, true, false, hasRecipe, true);
            if (hasRecipe)
            {
                _recipeRow.SetRecipe(recipe.InputCost, recipe.OutputGood, recipe.OutputAmount, StockpileAmounts());
                UiKit.SetText(_recipeTime, $"every {recipe.CycleSeconds:0}s");
            }

            UiKit.SetText(_detailsText, factory.GetStatusLabel());
            _autoProgressBar.Set(factory.Progress, $"{Mathf.RoundToInt(factory.Progress * 100f)}%",
                factory.IsPaused ? UiStyles.BarFillPaused : UiStyles.BarFillProgress);
            _autoPauseButton.ThemeTypeVariation = factory.IsPaused ? UiStyles.HudSmallPausedButton : UiStyles.HudSmallButton;
            _autoPauseButton.Text = factory.IsPaused ? "Resume Production" : "Pause Production";
            return;
        }

        ResetSections(true, false, false, false, false, false, false, true);
        if (building.IsTurret && building.Turret != null)
        {
            MatchConfig? config = _match != null ? _match.Config : null;
            float range = config != null ? config.TurretRange : 9f;
            int damage = config != null ? config.TurretDamage : 12;
            UiKit.SetText(_detailsText, $"{building.Turret.GetStatusLabel()}\nDamage {damage}  •  Range {range:0}m");
        }
        else if (building.TryGetStationResourceType(out RawResourceType stationResource))
        {
            int inRange = _match != null ? _match.CountDepositsServing(building) : 0;
            UiKit.SetText(_detailsText, $"Operational  •  {stationResource}  •  {inRange} Deposit(s) in range");
        }
        else
        {
            UiKit.SetText(_detailsText, "Operational");
        }
    }

    private void ShowRobot(Robot robot)
    {
        bool worker = robot.Type == RobotType.Worker && robot.Worker != null;
        bool combat = robot.Type == RobotType.CombatRobot;
        ResetSections(true, worker, combat, false, false, false, false, true);

        UiKit.SetText(_titleText, robot.DisplayName);
        string activity = robot.ActivityLabel;
        if (combat && robot.Combat != null && !string.IsNullOrEmpty(robot.Combat.LastStatusNote))
        {
            activity = $"{activity}  •  {robot.Combat.LastStatusNote}";
        }

        if (combat)
        {
            activity = $"{activity}\n{AutoRearmNote(robot)}";
        }

        UiKit.SetText(_detailsText, activity);
        SetHp(robot.CurrentHp, robot.MaxHp);

        if (worker)
        {
            WorkerBehavior w = robot.Worker!;
            var good = w.CargoType.ToGoodType();
            _cargoBar.SetIcon(UiIcons.Good(good), w.HasCargo ? Colors.White : UiTheme.Palette("icon_cargo_empty"));
            _cargoBar.Set(w.CarryCapacity > 0 ? w.CargoAmount / (float)w.CarryCapacity : 0f,
                $"Cargo {w.CargoAmount}/{w.CarryCapacity}", UiStyles.BarFill(good));
        }

        if (combat)
        {
            int capacity = robot.MagazineCapacity;
            _magazineBar.Set(capacity > 0 ? robot.CurrentAmmo / (float)capacity : 0f,
                $"Magazine {robot.CurrentAmmo}/{capacity}", UiStyles.BarFillAmmo);
        }
    }

    private void ShowRobotGroups(IReadOnlyList<Robot> robots)
    {
        int workers = 0;
        int combat = 0;
        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r == null || !r.IsAlive)
            {
                continue;
            }

            if (r.Type == RobotType.CombatRobot)
            {
                combat++;
            }
            else
            {
                workers++;
            }
        }

        ResetSections(false, false, false, true, false, false, false, true);
        int total = workers + combat;
        UiKit.SetText(_titleText, total == 1 ? "1 Robot" : $"{total} Robots");
        UiKit.SetText(_detailsText, _side != null ? "Right-click to order" : "Click a group to select only those");
        SetGroup(RobotType.Worker, workers);
        SetGroup(RobotType.CombatRobot, combat);
        _robotTiles.ShowRobots(robots);
    }

    private void SetGroup(RobotType type, int count)
    {
        UiKit.SetActive(_groupButtons[type], count > 0);
        UiKit.SetText(_groupCounts[type], $"×{count}");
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
        if (lan != null && lan.IsLanGuest)
        {
            _match?.LanSync?.SendToggleFactoryPauseToHost(selected);
            return;
        }

        selected.AutomaticFactory?.TogglePaused();
        RefreshNow();
    }

    private void OnGroupClicked(RobotType type)
    {
        if (_selection == null)
        {
            return;
        }

        if (_match?.LastView != null)
        {
            List<EntityId> ids = SelectedIdsOf(type);
            if (ids.Count == 0)
            {
                return;
            }

            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            _selection.KeepOnly(ids);
            RefreshNow();
            return;
        }

        List<Robot> only = new();
        IReadOnlyList<Robot> robots = _selection.SelectedRobots;
        for (int i = 0; i < robots.Count; i++)
        {
            if (robots[i] != null && robots[i].IsAlive && robots[i].Type == type)
            {
                only.Add(robots[i]);
            }
        }

        if (only.Count == 0)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _selection.ReplaceWithRobots(only);
        RefreshNow();
    }

    private GoodAmounts? StockpileAmounts()
    {
        return _side != null && _match != null ? _match.GoodsOf(_side.Side) : null;
    }
}
