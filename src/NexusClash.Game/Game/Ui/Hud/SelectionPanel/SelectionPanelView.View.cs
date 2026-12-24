using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The selection panel drawn from the local viewer's <see cref="MatchView"/>: the selected ids are
/// looked up in the view, so an enemy shows only what the viewer may know (no activity, cargo,
/// Magazine or factory state) and a selected id that left the view simply drops out. Before the
/// first view (a LAN Guest waiting for the Host) the panel stays hidden.
/// </summary>
public sealed partial class SelectionPanelView
{
    private readonly List<RobotView> _selectedViews = new();

    private void RefreshFromView(MatchView view)
    {
        if (_selection.HasBuildingSelection)
        {
            if (!view.TryGetBuilding(_selection.SelectedBuildingId, out BuildingView building))
            {
                _removalBar.Clear();
                Hide();
                return;
            }

            Show();
            RefreshAutoRearmButton(null);
            ShowBuilding(building, view);
            _removalBar.Refresh(
                _selection.SelectedBuilding,
                _side != null && _match != null && !building.IsRemembered && building.Side == _match.ControlledSide,
                _match);
            RefitAndAnchor();
            return;
        }

        _removalBar.Clear();
        _selectedViews.Clear();
        foreach (EntityId id in _selection.SelectedRobotIds)
        {
            if (view.TryGetRobot(id, out RobotView robot))
            {
                _selectedViews.Add(robot);
            }
        }

        if (_selectedViews.Count == 0)
        {
            Hide();
            return;
        }

        Show();
        RefreshAutoRearmButton(_selectedViews);
        if (_selectedViews.Count == 1)
        {
            ShowRobot(_selectedViews[0]);
        }
        else
        {
            ShowRobotGroups(_selectedViews);
        }

        RefitAndAnchor();
    }

    private void ShowBuilding(BuildingView building, MatchView view)
    {
        string name = DefinitionIds.DisplayNameOf(building.Definition);
        DefinitionIds.TryGetBuildingType(building.Definition, out BuildingType type);
        if (building.IsRemembered)
        {
            ResetSections(false, false, false, false, false, false, false, true);
            UiKit.SetText(_titleText, name);
            UiKit.SetText(_detailsText, "Last seen here");
            return;
        }

        SetHp(building.Hp ?? 0, building.MaxHp);
        BuildingDetail? detail = building.Detail;
        if (building.IsUnderConstruction == true)
        {
            ResetSections(true, false, false, false, false, false, false, true);
            UiKit.SetText(_titleText, $"{name} (Constructing)");
            int pct = Mathf.RoundToInt((building.ConstructionProgress ?? 0f) * 100f);
            int builders = detail?.Builders ?? 0;
            if (detail == null)
            {
                UiKit.SetText(_detailsText, $"Constructing {pct}%");
            }
            else if (builders <= 0)
            {
                UiKit.SetText(_detailsText, pct > 0 ? $"Waiting for Worker  •  {pct}%" : "Waiting for Worker");
            }
            else
            {
                string workerLabel = builders == 1 ? "1 Worker" : $"{builders} Workers";
                UiKit.SetText(_detailsText, $"Constructing {pct}% ({detail.ConstructionSecondsLeft:0.0}s left)  •  {workerLabel}");
            }

            return;
        }

        UiKit.SetText(_titleText, name);
        SideId? controlledSide = _side == null ? null : _match != null ? _match.ControlledSide : _side.Side;
        bool mine = building.Side == controlledSide;
        if (mine && _side != null && detail?.RobotFactory != null && _selection.SelectedBuilding?.RobotFactory is { } robotFactory)
        {
            ResetSections(true, false, false, false, false, true, false, false);
            _factoryPanel.Refresh(robotFactory, _side, _match);
            return;
        }

        if (mine && detail?.AutomaticFactory is FactoryView factory)
        {
            FactoryRecipeTuning recipe = default;
            bool hasRecipe = _match?.Config != null && _match.Config.TryGetAutomaticRecipe(type, out recipe);
            ResetSections(true, false, false, false, true, false, hasRecipe, true);
            if (hasRecipe)
            {
                _recipeRow.SetRecipe(recipe.InputCost, recipe.OutputGood, recipe.OutputAmount, StockpileAmounts());
                UiKit.SetText(_recipeTime, $"every {recipe.CycleSeconds:0}s");
            }

            UiKit.SetText(_detailsText, StatusText.AutomaticFactory(factory, hasRecipe ? recipe : null));
            _autoProgressBar.Set(factory.Progress, $"{Mathf.RoundToInt(factory.Progress * 100f)}%",
                factory.IsPaused ? UiStyles.BarFillPaused : UiStyles.BarFillProgress);
            _autoPauseButton.ThemeTypeVariation = factory.IsPaused ? UiStyles.HudSmallPausedButton : UiStyles.HudSmallButton;
            _autoPauseButton.Text = factory.IsPaused ? "Resume Production" : "Pause Production";
            return;
        }

        ResetSections(true, false, false, false, false, false, false, true);
        if (type == BuildingType.Turret)
        {
            MatchConfig? config = _match?.Config;
            float range = config != null ? config.TurretRange : 9f;
            int damage = config != null ? config.TurretDamage : 12;
            string weapon = $"Damage {damage}  •  Range {range:0}m";
            UiKit.SetText(_detailsText, detail?.Turret is TurretView turret ? $"{StatusText.Turret(turret, _match?.Definitions?.GetBuilding(building.Definition).WeaponGood)}\n{weapon}" : weapon);
        }
        else if (BuildingCatalog.TryGetStationGood(type, out DefinitionId stationGood))
        {
            int inRange = CountDepositsServing(view, building.Position, stationGood);
            UiKit.SetText(_detailsText, $"Operational  •  {GoodCatalog.GetDisplayName(stationGood)}  •  {inRange} Deposit(s) in range");
        }
        else
        {
            UiKit.SetText(_detailsText, "Operational");
        }
    }

    private int CountDepositsServing(MatchView view, System.Numerics.Vector3 station, DefinitionId good)
    {
        float range = _match?.Config != null ? _match.Config.ResourceStationDepositRange : 0f;
        float rangeSqr = range * range;
        int count = 0;
        foreach (DepositView deposit in view.Deposits)
        {
            if (deposit.IsDepleted || deposit.Good != good)
            {
                continue;
            }

            System.Numerics.Vector3 delta = deposit.Position - station;
            if ((delta.X * delta.X) + (delta.Z * delta.Z) <= rangeSqr)
            {
                count++;
            }
        }

        return count;
    }

    private void ShowRobot(RobotView robot)
    {
        RobotDetail? detail = robot.Detail;
        bool worker = robot.IsWorker && detail != null;
        bool combat = !robot.IsWorker && detail != null;
        ResetSections(true, worker, combat, false, false, false, false, detail != null);
        UiKit.SetText(_titleText, DefinitionIds.DisplayNameOf(robot.Definition));
        SetHp(robot.Hp, robot.MaxHp);
        if (detail == null)
        {
            return;
        }

        DefinitionId? weaponGood = _match?.Definitions?.GetRobot(robot.Definition).WeaponGood;
        string activity = StatusText.Activity(detail.Activity, weaponGood);
        string stop = StatusText.Stop(detail.Stop, weaponGood);
        if (combat && !string.IsNullOrEmpty(stop))
        {
            activity = $"{activity}  •  {stop}";
        }

        if (combat)
        {
            activity = $"{activity}\n{(detail.AutoRearm ? "Auto-rearm on" : "Auto-rearm off")}";
        }

        UiKit.SetText(_detailsText, activity);
        if (worker)
        {
            int carry = WorkerOrderPlanner.GetCarryCapacity(_match);
            DefinitionId? good = detail.Cargo;
            _cargoBar.SetIcon(UiIcons.Good(good ?? GoodCatalog.All[0]), detail.CargoAmount > 0 ? Colors.White : UiTheme.Palette("icon_cargo_empty"));
            _cargoBar.Set(carry > 0 ? detail.CargoAmount / (float)carry : 0f,
                $"Cargo {detail.CargoAmount}/{carry}", UiStyles.BarFillGood, GoodCatalog.GetBarColor(good));
        }

        if (combat)
        {
            int capacity = detail.MagazineCapacity;
            int ammo = detail.Ammo ?? 0;
            _magazineBar.SetIcon(weaponGood is { } fired ? UiIcons.Good(fired) : null, Colors.White);
            _magazineBar.Set(capacity > 0 ? ammo / (float)capacity : 0f, $"Magazine {ammo}/{capacity}", UiStyles.BarFillMagazine);
        }
    }

    private void ShowRobotGroups(IReadOnlyList<RobotView> robots)
    {
        int workers = 0;
        int combat = 0;
        foreach (RobotView robot in robots)
        {
            if (robot.IsWorker)
            {
                workers++;
            }
            else
            {
                combat++;
            }
        }

        ResetSections(false, false, false, true, false, false, false, true);
        int total = workers + combat;
        UiKit.SetText(_titleText, total == 1 ? "1 Robot" : $"{total} Robots");
        UiKit.SetText(_detailsText, _side != null ? "Right-click to order" : "Click a group to select only those");
        SetGroup(RobotType.Worker, workers);
        SetGroup(RobotType.CombatRobot, combat);
        _robotTiles.ShowRobots(robots, WorkerOrderPlanner.GetCarryCapacity(_match));
    }

    /// <summary>The selected Robots of <paramref name="type"/> the view still holds.</summary>
    private List<EntityId> SelectedIdsOf(RobotType type)
    {
        List<EntityId> only = new();
        MatchView? view = _match?.LastView;
        if (view == null)
        {
            return only;
        }

        foreach (EntityId id in _selection.SelectedRobotIds)
        {
            if (view.TryGetRobot(id, out RobotView robot) && robot.IsWorker == (type == RobotType.Worker))
            {
                only.Add(id);
            }
        }

        return only;
    }
}
