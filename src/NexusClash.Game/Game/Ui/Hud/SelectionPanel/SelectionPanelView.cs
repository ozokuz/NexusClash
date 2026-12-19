using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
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

    [Export] private UiPanel panel = null!;
    [Export] private Label titleText = null!;
    [Export] private Label detailsText = null!;

    [Export] private HBoxContainer recipeRoot = null!;
    [Export] private UiCostRow recipeRow = null!;
    [Export] private Label recipeTime = null!;

    [Export] private UiBarRow hpBar = null!;
    [Export] private UiBarRow cargoBar = null!;
    [Export] private UiBarRow magazineBar = null!;

    [Export] private HBoxContainer groupsRoot = null!;
    [Export] private UiButton workerGroupButton = null!;
    [Export] private UiButton combatGroupButton = null!;
    [Export] private Label workerGroupCount = null!;
    [Export] private Label combatGroupCount = null!;
    [Export] private TextureRect workerGroupIcon = null!;
    [Export] private TextureRect combatGroupIcon = null!;

    [Export] private VBoxContainer autoFactoryRoot = null!;
    [Export] private UiBarRow autoProgressBar = null!;
    [Export] private UiButton autoPauseButton = null!;

    [Export] private RobotFactoryPanelView factoryPanel = null!;
    [Export] private BuildingRemovalBar removalBar = null!;

    private readonly Dictionary<RobotType, UiButton> groupButtons = new();
    private readonly Dictionary<RobotType, Label> groupCounts = new();

    private SelectionManager selection = null!;
    private SideState? side;
    private MatchController? match;

    public UiPanel Panel => panel;
    public Label TitleLabel => titleText;
    public Label DetailsLabel => detailsText;
    public UiCostRow RecipeRow => recipeRow;
    public UiBarRow HpBar => hpBar;
    public UiBarRow CargoBar => cargoBar;
    public UiBarRow MagazineBar => magazineBar;
    public bool IsVisible => GodotObject.IsInstanceValid(panel) && panel.Visible;
    public RobotFactoryPanelView FactoryPanel => factoryPanel;
    public BuildingRemovalBar RemovalBar => removalBar;

    public UiButton GroupButton(RobotType type) => groupButtons[type];
    public string GroupCountText(RobotType type) => groupCounts[type].Text;
    public bool IsGroupsShown => groupsRoot.Visible;
    public bool IsAutoFactoryShown => autoFactoryRoot.Visible;
    public UiButton AutoFactoryPauseButton => autoPauseButton;

    public override void _Ready()
    {
        recipeRow.SetCost(default);
        magazineBar.SetIcon(UiIcons.Good(GoodType.Ammo), Colors.White);
        BindGroup(RobotType.Worker, workerGroupButton, workerGroupCount, workerGroupIcon);
        BindGroup(RobotType.CombatRobot, combatGroupButton, combatGroupCount, combatGroupIcon);
        robotTiles.TileClicked += OnRobotTileClicked;
    }

    private void BindGroup(RobotType type, UiButton tile, Label count, TextureRect icon)
    {
        icon.Texture = UiIcons.Robot(type);
        string plural = BuildingCatalog.GetRobotDisplayName(type) + "s";
        UiKit.AddTooltip(tile, new TooltipContent { Title = plural, Body = "Click to select only these." });
        groupButtons[type] = tile;
        groupCounts[type] = count;
    }

    /// <summary>Connected to the Worker group tile in selection_panel.tscn.</summary>
    public void OnWorkerGroupPressed() => OnGroupClicked(RobotType.Worker);

    /// <summary>Connected to the Combat robot group tile in selection_panel.tscn.</summary>
    public void OnCombatGroupPressed() => OnGroupClicked(RobotType.CombatRobot);

    public void Hide()
    {
        if (panel.Visible)
        {
            panel.Visible = false;
        }
    }

    /// <summary>
    /// Shows the info card of the selection. <paramref name="playerSide"/> is the Side the local player
    /// controls; without one (a Spectator) every card is read-only.
    /// </summary>
    public void Refresh(SelectionManager selectionManager, SideState? playerSide, MatchController? matchController)
    {
        selection = selectionManager;
        side = playerSide;
        match = matchController ?? MatchController.FindFor(this);

        if (selection == null || (!selection.HasRobotSelection && !selection.HasBuildingSelection))
        {
            Hide();
            return;
        }

        if (selection.HasBuildingSelection)
        {
            Building? building = selection.SelectedBuilding;
            if (building == null || !building.IsAlive)
            {
                Hide();
                return;
            }

            Show();
            RefreshAutoRearmButton(null);
            ShowBuilding(building);
            removalBar.Refresh(building, side != null && match != null && building.Side == match.ControlledSide, match);
            RefitAndAnchor();
            return;
        }

        removalBar.Clear();
        IReadOnlyList<Robot> robots = selection.SelectedRobots;
        if (robots.Count == 1)
        {
            Robot single = robots[0];
            if (single == null || !single.IsAlive)
            {
                Hide();
                return;
            }

            Show();
            RefreshAutoRearmButton(robots);
            ShowRobot(single);
            RefitAndAnchor();
            return;
        }

        Show();
        RefreshAutoRearmButton(robots);
        ShowRobotGroups(robots);
        RefitAndAnchor();
    }

    private void RefitAndAnchor()
    {
        panel.RefitToContent();
        Vector2 sz = panel.Size;
        panel.OffsetLeft = -(ScreenMargin + sz.X);
        panel.OffsetRight = -ScreenMargin;
        panel.OffsetTop = -(ScreenMargin + sz.Y);
        panel.OffsetBottom = -ScreenMargin;
    }

    private void Show()
    {
        if (!panel.Visible)
        {
            panel.Visible = true;
        }
    }

    private void ResetSections(bool hp, bool cargo, bool magazine, bool groups, bool autoFactory, bool robotFactory, bool recipe, bool details)
    {
        UiKit.SetActive(hpBar, hp);
        UiKit.SetActive(cargoBar, cargo);
        UiKit.SetActive(magazineBar, magazine);
        UiKit.SetActive(groupsRoot, groups);
        UiKit.SetActive(robotTiles, groups);
        UiKit.SetActive(autoFactoryRoot, autoFactory);
        UiKit.SetActive(recipeRoot, recipe);
        UiKit.SetActive(detailsText, details);
        factoryPanel.SetShown(robotFactory);
    }

    private void ShowBuilding(Building building)
    {
        SetHp(building.CurrentHp, building.MaxHp);

        if (building.IsUnderConstruction)
        {
            ResetSections(true, false, false, false, false, false, false, true);
            UiKit.SetText(titleText, $"{building.DisplayName} (Constructing)");
            int pct = Mathf.RoundToInt(building.ConstructionProgress * 100f);
            int builders = building.ActiveBuilderCount;
            if (builders <= 0)
            {
                UiKit.SetText(detailsText, pct > 0 ? $"Waiting for Worker  •  {pct}%" : "Waiting for Worker");
            }
            else
            {
                string workerLabel = builders == 1 ? "1 Worker" : $"{builders} Workers";
                UiKit.SetText(detailsText, $"Constructing {pct}% ({building.EffectiveConstructionRemainingSeconds:0.0}s left)  •  {workerLabel}");
            }
            return;
        }

        UiKit.SetText(titleText, building.DisplayName);

        SideId? controlledSide = side == null ? null : match != null ? match.ControlledSide : side.Side;
        if (building.IsRobotFactory && building.RobotFactory != null && side != null && building.Side == controlledSide)
        {
            ResetSections(true, false, false, false, false, true, false, false);
            factoryPanel.Refresh(building.RobotFactory, side, match);
            return;
        }

        if (building.IsAutomaticFactory && building.AutomaticFactory != null && building.Side == controlledSide)
        {
            AutomaticFactory factory = building.AutomaticFactory;
            bool hasRecipe = factory.TryGetRecipe(out FactoryRecipeTuning recipe);
            ResetSections(true, false, false, false, true, false, hasRecipe, true);
            if (hasRecipe)
            {
                recipeRow.SetRecipe(recipe.InputCost, recipe.OutputGood, recipe.OutputAmount, StockpileAmounts());
                UiKit.SetText(recipeTime, $"every {recipe.CycleSeconds:0}s");
            }

            UiKit.SetText(detailsText, factory.GetStatusLabel());
            autoProgressBar.Set(factory.Progress, $"{Mathf.RoundToInt(factory.Progress * 100f)}%",
                factory.IsPaused ? UiStyles.BarFillPaused : UiStyles.BarFillProgress);
            autoPauseButton.ThemeTypeVariation = factory.IsPaused ? UiStyles.HudSmallPausedButton : UiStyles.HudSmallButton;
            autoPauseButton.Text = factory.IsPaused ? "Resume Production" : "Pause Production";
            return;
        }

        ResetSections(true, false, false, false, false, false, false, true);
        if (building.IsTurret && building.Turret != null)
        {
            MatchConfig? config = match != null ? match.Config : null;
            float range = config != null ? config.TurretRange : 9f;
            int damage = config != null ? config.TurretDamage : 12;
            UiKit.SetText(detailsText, $"{building.Turret.GetStatusLabel()}\nDamage {damage}  •  Range {range:0}m");
        }
        else if (building.TryGetStationResourceType(out RawResourceType stationResource))
        {
            int inRange = match != null ? match.CountDepositsServing(building) : 0;
            UiKit.SetText(detailsText, $"Operational  •  {stationResource}  •  {inRange} Deposit(s) in range");
        }
        else
        {
            UiKit.SetText(detailsText, "Operational");
        }
    }

    private void ShowRobot(Robot robot)
    {
        bool worker = robot.Type == RobotType.Worker && robot.Worker != null;
        bool combat = robot.Type == RobotType.CombatRobot;
        ResetSections(true, worker, combat, false, false, false, false, true);

        UiKit.SetText(titleText, robot.DisplayName);
        string activity = robot.ActivityLabel;
        if (combat && robot.Combat != null && !string.IsNullOrEmpty(robot.Combat.LastStatusNote))
        {
            activity = $"{activity}  •  {robot.Combat.LastStatusNote}";
        }

        if (combat)
        {
            activity = $"{activity}\n{AutoRearmNote(robot)}";
        }

        UiKit.SetText(detailsText, activity);
        SetHp(robot.CurrentHp, robot.MaxHp);

        if (worker)
        {
            WorkerBehavior w = robot.Worker!;
            var good = w.CargoType.ToGoodType();
            cargoBar.SetIcon(UiIcons.Good(good), w.HasCargo ? Colors.White : UiTheme.Palette("icon_cargo_empty"));
            cargoBar.Set(w.CarryCapacity > 0 ? w.CargoAmount / (float)w.CarryCapacity : 0f,
                $"Cargo {w.CargoAmount}/{w.CarryCapacity}", UiStyles.BarFill(good));
        }

        if (combat)
        {
            int capacity = robot.MagazineCapacity;
            magazineBar.Set(capacity > 0 ? robot.CurrentAmmo / (float)capacity : 0f,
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
        UiKit.SetText(titleText, total == 1 ? "1 Robot" : $"{total} Robots");
        UiKit.SetText(detailsText, side != null ? "Right-click to order" : "Click a group to select only those");
        SetGroup(RobotType.Worker, workers);
        SetGroup(RobotType.CombatRobot, combat);
        robotTiles.ShowRobots(robots);
    }

    private void SetGroup(RobotType type, int count)
    {
        UiKit.SetActive(groupButtons[type], count > 0);
        UiKit.SetText(groupCounts[type], $"×{count}");
    }

    private void SetHp(int hp, int maxHp)
    {
        hpBar.Set(maxHp > 0 ? hp / (float)maxHp : 0f, $"{hp}/{maxHp}", UiStyles.BarFillGreen);
    }

    private void RefreshNow()
    {
        if (selection != null)
        {
            Refresh(selection, side, match);
        }
    }

    /// <summary>Connected to the automatic factory's pause button in selection_panel.tscn.</summary>
    public void OnAutoFactoryPauseClicked()
    {
        SideId? controlledSide = match != null ? match.ControlledSide : SideId.Cyan;
        Building? selected = selection != null ? selection.SelectedBuilding : null;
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
            match?.LanSync?.SendToggleFactoryPauseToHost(selected);
            return;
        }

        selected.AutomaticFactory?.TogglePaused();
        RefreshNow();
    }

    private void OnGroupClicked(RobotType type)
    {
        if (selection == null)
        {
            return;
        }

        List<Robot> only = new();
        IReadOnlyList<Robot> robots = selection.SelectedRobots;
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
        selection.ReplaceWithRobots(only);
        RefreshNow();
    }

    private GoodAmounts? StockpileAmounts()
    {
        return side != null && side.Stockpile != null ? side.Stockpile.Amounts : null;
    }
}
