using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Research;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Weather;
using NexusClash.Ui.Kit;
using NexusClash.World.Clearing;
using NexusClash.World.Places;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The selection panel drawn from the local viewer's <see cref="MatchView"/>: the selected ids are
/// looked up in the view, so an enemy shows only what the viewer may know (no activity, cargo,
/// Magazine or factory state) and a selected id that left the view simply drops out. Before the
/// first view (a LAN Guest waiting for the Host) the panel stays hidden.
/// </summary>
public sealed partial class SelectionPanelView
{
    private readonly List<UnitView> _selectedViews = new();

    /// <summary>The match's Goods, which name and draw what the panel shows; the shipped ones without a match.</summary>
    private MatchGoods Goods => _match?.Config?.Goods ?? MatchGoods.Shipped;

    /// <summary>The rules of the match's mode; null without a match.</summary>
    private MatchModeRecord? ModeRules => _match is { Config: { } config, Definitions: { } definitions } ? definitions.ModeOrDefault(config.Mode) : null;

    private void RefreshFromView(MatchView view)
    {
        if (_selection.HasBuildingSelection)
        {
            if (!view.TryGetBuilding(_selection.SelectedBuildingId, out BuildingView building))
            {
                _removalBar.Clear();
                _crankBar.Clear();
                _landBar.Clear();
                _neighbourhoodBar.Clear();
                _cardBar.Clear();
                _coverBar.Clear();
                _recipeList.Clear();
                _paidArrivalBar.Clear();
                _storeBar.Clear();
                _haulingBar.Clear();
                _warmthBar.Clear();
                _linesBar.Clear();
                _powerBar.Clear();
                _workshopBar.Clear();
                _tierBar.Clear();
                _homeBar.Clear();
                _commonsBar.Clear();
                _postBar.Clear();
                _marketPostBar.Clear();
                _studyBar.Clear();
                _knowHowBar.Clear();
                _settlementBar.Clear();
                _statecraftBar.Clear();
                _learningBar.Clear();
                _reasonBar.Clear();
                Hide();
                return;
            }

            Show();
            RefreshAutoRearmButton(null);
            RefreshClearButton(null);
            _batteryBar.Clear();
            _airBar.Clear();
            RefreshRetrainButtons(null);
            RefreshAbilities(null);
            ShowBuilding(building, view);
            if (!building.IsRemembered)
            {
                AddDetailsLine(StatusText.Switching(building.Switching, _match?.Definitions, Goods));
                AddDetailsLine(StatusText.Conditions(building.Conditions, GroundText.Stopped(_match?.Config.PlayedGround)));
                AddDetailsLine(StatusText.Folded(building.Folding));
                AddDetailsLine(StatusText.Land(building.Detail?.AutomaticFactory?.Tiredness));
                AddDetailsLine(BatteryText.Of(building.Detail?.Charging));
                AddDetailsLine(StatusText.LeavesIn(building.Detail?.SecondsLeft));
                AddDetailsLine(NeighbourText.Bonus(building.Detail?.Neighbours, ModeRules?.IsCombatOff == true));
                AddDetailsLine(GreatStudyOf(building) is { } great ? LearningText.Upgrade(building.Upgrade, great.DisplayName) : NeighbourhoodText.Upgrade(building.Upgrade, ModeRules));
                AddDetailsLine(HomeText.Of(building.Upgrade, _match?.Config));
                AddDetailsLine(NeighbourhoodText.Status(building.Detail?.Neighbourhood, ModeRules?.Economy?.Neighbourhood, Goods));
                AddDetailsLine(StockpileText(view, building.Side));
            }

            bool isWorking = !building.IsRemembered && building.IsUnderConstruction != true;
            InteriorView? lodgers = isWorking ? LodgersIn(building) : null;
            RefreshCrew(lodgers ?? (isWorking ? building.Detail?.Interior : null), lodgers != null || _match?.ControlledSide == building.Side, hasSpeed: building.Post == null);
            RefreshHeroHome(isWorking ? building : null);
            _recipeList.Refresh(building, _match, isWorking && _side != null && _match?.ControlledSide == building.Side, StockpileAmounts(), Goods);
            _crankBar.Refresh(building, _match, isWorking && _side != null && _match?.ControlledSide == building.Side);
            _cardBar.Refresh(building, _match);
            _coverBar.Refresh(building, _match);
            _neighbourhoodBar.Refresh(building, _match);
            _landBar.Refresh(building, _match);
            _paidArrivalBar.Refresh(building, _match, isWorking && _side != null && _match?.ControlledSide == building.Side);
            _storeBar.Refresh(building, _match, isWorking && _side != null && _match?.ControlledSide == building.Side);
            _haulingBar.Refresh(building, _match, _side != null && !building.IsRemembered && _match?.ControlledSide == building.Side);
            _warmthBar.Refresh(building, _match, isWorking && _side != null && _match?.ControlledSide == building.Side);
            _linesBar.Refresh(building, _match, isWorking && _side != null && _match?.ControlledSide == building.Side);
            _powerBar.Refresh(building, _match, _side != null && _match?.ControlledSide == building.Side);
            _workshopBar.Refresh(building, _match, isWorking && _side != null && _match?.ControlledSide == building.Side);
            _tierBar.Refresh(building, _match, _side != null && !building.IsRemembered && _match?.ControlledSide == building.Side);
            _homeBar.Refresh(building, _match, isWorking && _side != null && _match?.ControlledSide == building.Side);
            _commonsBar.Refresh(building, _match, isWorking && _side != null && _match?.ControlledSide == building.Side);
            _postBar.Refresh(building, _match, isWorking && _side != null && _match?.ControlledSide == building.Side);
            _marketPostBar.Refresh(building, _match, isWorking && _side != null && _match?.ControlledSide == building.Side);
            _studyBar.Refresh(building, _match, _side != null && _match?.ControlledSide == building.Side);
            _knowHowBar.Refresh(building, _match, _side != null && _match?.ControlledSide == building.Side);
            _settlementBar.Refresh(building, _match, _side != null && _match?.ControlledSide == building.Side);
            _statecraftBar.Refresh(building, _match, _side != null && _match?.ControlledSide == building.Side);
            _learningBar.Refresh(building, _match, isWorking && _side != null && _match?.ControlledSide == building.Side);
            _reasonBar.Refresh(building, _match, _side != null && _match?.ControlledSide == building.Side);
            _removalBar.Refresh(
                _selection.SelectedBuilding,
                _side != null && _match != null && !building.IsRemembered && building.Side == _match.ControlledSide,
                _match);
            RefitAndAnchor();
            return;
        }

        _removalBar.Clear();
        _crankBar.Clear();
        _landBar.Clear();
        _neighbourhoodBar.Clear();
        _cardBar.Clear();
        _coverBar.Clear();
        _recipeList.Clear();
        _paidArrivalBar.Clear();
        _storeBar.Clear();
        _haulingBar.Clear();
        _warmthBar.Clear();
        _linesBar.Clear();
        _powerBar.Clear();
        _workshopBar.Clear();
        _tierBar.Clear();
        _homeBar.Clear();
        _commonsBar.Clear();
        _postBar.Clear();
        _marketPostBar.Clear();
        _studyBar.Clear();
        _knowHowBar.Clear();
        _settlementBar.Clear();
        _statecraftBar.Clear();
        _learningBar.Clear();
        _reasonBar.Clear();
        _selectedViews.Clear();
        foreach (EntityId id in _selection.SelectedUnitIds)
        {
            if (view.TryGetUnit(id, out UnitView unit))
            {
                _selectedViews.Add(unit);
            }
        }

        if (_selectedViews.Count == 0)
        {
            Hide();
            return;
        }

        Show();
        RefreshAutoRearmButton(_selectedViews);
        RefreshClearButton(_selectedViews);
        _batteryBar.Refresh(_selectedViews, _match, _side != null);
        _airBar.Refresh(_selectedViews, _match, _side != null);
        if (_selectedViews.Count == 1)
        {
            ShowUnit(_selectedViews[0]);
        }
        else
        {
            ShowUnitGroups(_selectedViews);
        }

        RefreshRetrainButtons(_selectedViews);
        RefreshCrew(null, isMine: false);
        RefreshAbilities(_selectedViews);
        RefreshHeroHome(null);

        RefitAndAnchor();
    }

    /// <summary>What <paramref name="building"/> can be made in place to study in, or was.</summary>
    private GreatStudyDefinition? GreatStudyOf(BuildingView building) => _match?.Config?.Buildings.Find(building.Definition)?.GreatStudy;

    private void ShowBuilding(BuildingView building, MatchView view)
    {
        string name = building.Upgrade is { IsClosed: false } && GreatStudyOf(building) is { } great ? great.DisplayName : MatchConfig.DisplayNameOf(building.Definition, _match?.Config);
        BuildingDefinition? definition = (_match?.Config?.Buildings ?? BuildingCatalog.Default).Find(building.Definition);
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
            else if (ClearedFirst(building) is { Pieces.Count: > 0 } clearing)
            {
                UiKit.SetText(_detailsText, $"Clearing the ground: {ClearingText.Pieces(clearing, _match!.Config)} to go  •  {(builders == 1 ? "1 Worker" : $"{builders} Workers")}");
            }
            else if (IsShortOfGoods(building))
            {
                UiKit.SetText(_detailsText, $"Waiting for Goods  •  {pct}%");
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
        string housing = StatusText.Housing(detail?.Home?.Housing ?? definition?.Housing ?? 0, detail?.Arrivals, _match?.Config);
        if (mine && _side != null && detail?.ProductionBuilding != null && _selection.SelectedBuilding?.ProductionBuilding is { } productionBuilding)
        {
            ResetSections(true, false, false, false, false, true, false, details: housing.Length > 0);
            UiKit.SetText(_detailsText, housing);
            _factoryPanel.Refresh(productionBuilding, _side, _match);
            return;
        }

        if (mine && detail?.AutomaticFactory is FactoryView factory)
        {
            ValueList<FactoryRecipeRecord> recipes = _match?.Definitions is MatchDefinitions definitions && ModeRules is MatchModeRecord mode
                ? [.. definitions.RecipesOf(building.Definition).Select(recipe => ShockSources.InShock(view, definitions, mode, building.Id, SideCards.RecipeFor(view, mode, building.Side, definitions.AsUpgraded(recipe, building.WorkingUpgrade, mode, _match.MasterTimesAt(building)))))]
                : [];
            FactoryRecipeRecord? active = recipes.FirstOrDefault(recipe => recipe.Id == factory.Recipe);
            if (active != null && building.Conditions.HasFlag(BuildingConditionFlags.TiredField) && _match?.Definitions?.GetBuilding(building.Definition).Field is FieldRecord field)
            {
                active = active with { Outputs = field.TiredHarvestOf(active.Outputs) };
            }

            ResetSections(true, false, false, false, true, false, recipes.Count == 1, true);
            if (recipes.Count == 1)
            {
                _recipeRow.SetRecipe(recipes[0].Inputs, recipes[0].Outputs, StockpileAmounts(), _match?.Config?.Goods);
                UiKit.SetText(_recipeTime, StatusText.CycleTime(recipes[0].CycleSeconds));
            }

            UiKit.SetText(_detailsText, WithLine(StatusText.AutomaticFactory(factory, active, Goods), housing));
            _autoProgressBar.Set(factory.Progress, $"{Mathf.RoundToInt(factory.Progress * 100f)}%",
                factory.IsPaused ? UiStyles.BarFillPaused : UiStyles.BarFillProgress);
            _autoPauseButton.ThemeTypeVariation = factory.IsPaused ? UiStyles.HudSmallPausedButton : UiStyles.HudSmallButton;
            _autoPauseButton.Text = factory.IsPaused ? "Resume Production" : "Pause Production";
            return;
        }

        ResetSections(true, false, false, false, false, false, false, true);
        string state = building.Conditions.HasFlag(BuildingConditionFlags.Broken) ? "Not operational" : building.Conditions.HasFlag(BuildingConditionFlags.OnClosedGround) ? GroundText.Under(_match?.Config.PlayedGround) : building.Conditions.HasFlag(BuildingConditionFlags.ClosedForTier) ? "Closed" : "Operational";
        if (definition is { IsTurret: true })
        {
            string weapon = $"Damage {_match?.Definitions?.GetBuilding(building.Definition).WeaponDamage ?? definition.WeaponDamage}  •  Range {definition.WeaponRange:0}m";
            string status = detail?.Turret is TurretView turret ? $"{StatusText.Turret(turret, _match?.Definitions?.GetBuilding(building.Definition).WeaponGood, _match?.Config, hasTray: building.Stores.Count > 0)}\n{weapon}" : weapon;
            UiKit.SetText(_detailsText, WithLine(status, housing));
        }
        else if (definition?.StationGoodId is { } stationGood)
        {
            int inRange = _match?.Definitions is { } definitions ? StationSupply.At(view, definitions, _match.StartSettings(), building.Definition, building.Position).Deposits : 0;
            UiKit.SetText(_detailsText, WithLine($"{state}  •  {Goods.GetDisplayName(stationGood)}  •  {inRange} Deposit(s) in range", housing));
        }
        else
        {
            UiKit.SetText(_detailsText, WithLine((detail?.HeroHome == null ? InteriorText(detail?.Interior) : null) ?? state, housing));
        }
    }

    /// <summary>True for a Construction site that has been built as far as what was brought allows.</summary>
    private static bool IsShortOfGoods(BuildingView site) => site.StoreFor(StoreRole.Site) is { Limits.Total: > 0 and int due } brought
        && brought.Held.Total < due && (site.ConstructionProgress ?? 0f) * due >= brought.Held.Total - 0.5f;

    private static string WithLine(string text, string line) => line.Length > 0 ? $"{text}\n{line}" : text;

    private void ShowUnit(UnitView unit)
    {
        // A neutral Unit shows what it is and what it does now and no more, even to a Spectator.
        UnitDetail? detail = unit.Goal == null ? unit.Detail : null;
        bool combat = detail is { HasMagazine: true };
        int carry = detail?.CargoCapacity ?? 0;
        ResetSections(true, carry > 0, combat, false, false, false, false, detail != null);
        UiKit.SetText(_titleText, MatchConfig.DisplayNameOf(unit.Definition, _match?.Config));
        SetHp(unit.Hp, unit.MaxHp);
        if (detail == null)
        {
            AddDetailsLine(unit.Goal == null ? string.Empty : (_match?.Config?.Units ?? UnitCatalog.Default).Find(unit.Definition)?.Description ?? string.Empty);
            // What an animal is about to do is in its habit, which its description tells, not in what it does this moment.
            AddDetailsLine(_match?.Config is { } played && PlaceText.LeftBy(unit.Definition, played) is { Length: > 0 } left ? left : StatusText.Goal(unit.Goal));
            AddDetailsLine(StatusText.Conditions(unit, NameOf(unit.Definition)));
            return;
        }

        DefinitionId? weaponGood = _match?.Definitions?.GetUnit(unit.Definition).Weapon?.Magazine?.Good;
        string activity = StatusText.Activity(detail.Activity, weaponGood, _match?.Config);
        string stop = StatusText.Stop(detail.Stop, weaponGood, _match?.Config?.GetRearmBuildingName(unit.Side, weaponGood), _match?.Config);
        if (detail.CanRearm && !string.IsNullOrEmpty(stop))
        {
            activity = $"{activity}  •  {stop}";
        }

        if (detail.CanRearm)
        {
            activity = $"{activity}\n{(detail.AutoRearm ? "Auto-rearm on" : "Auto-rearm off")}";
        }

        UiKit.SetText(_detailsText, activity);
        AddDetailsLine(SupplyText.Of(detail));
        AddDetailsLine(OnFootText(unit));
        AddDetailsLine(ScentText(unit));
        AddDetailsLine(InformantsText(unit));
        AddDetailsLine(StatusText.Conditions(unit, NameOf(unit.Definition)));
        AddDetailsLine(StatusText.HomeGround(unit, _match?.Definitions?.GetUnit(unit.Definition).HomeGround));
        if (carry > 0)
        {
            DefinitionId? good = detail.Cargo;
            MatchGoods goods = Goods;
            _cargoBar.SetIcon(goods.GetIcon(good ?? goods.All[0]), detail.CargoAmount > 0 ? Colors.White : UiTheme.Palette("icon_cargo_empty"));

            // From a Bigger Station's Deposit it brings more than it carries for others.
            carry = Mathf.Max(carry, detail.CargoAmount);
            _cargoBar.Set(carry > 0 ? detail.CargoAmount / (float)carry : 0f,
                $"Cargo {detail.CargoAmount}/{carry}", UiStyles.BarFillGood, good is { } held ? goods.Find(held)?.BarColor ?? Colors.White : Colors.White);
        }

        if (combat)
        {
            int capacity = detail.MagazineCapacity;
            int ammo = detail.Ammo ?? 0;
            _magazineBar.SetIcon(weaponGood is { } fired ? Goods.GetIcon(fired) : null, Colors.White);
            _magazineBar.Set(capacity > 0 ? ammo / (float)capacity : 0f, $"Magazine {ammo}/{capacity}", UiStyles.BarFillMagazine);
        }
    }

    private void ShowUnitGroups(IReadOnlyList<UnitView> units)
    {
        ShowGroupsOf(_match?.Config?.Units ?? UnitCatalog.Default);
        ResetSections(false, false, false, true, false, false, false, true);
        int total = units.Count;
        UiKit.SetText(_titleText, total == 1 ? "1 Unit" : $"{total} Units");
        UiKit.SetText(_detailsText, _side != null ? "Right-click to order" : "Click a group to select only those");
        AddDetailsLine(SupplyText.Of(units));
        foreach (UnitCountTile group in _groups.Values)
        {
            SetGroup(group, units.Count(unit => unit.Definition == group.Type));
        }

        _unitTiles.ShowUnits(units, _shownUnits!);
    }

    /// <summary>The selected Units of <paramref name="type"/> the view still holds.</summary>
    private List<EntityId> SelectedIdsOf(DefinitionId type)
    {
        List<EntityId> only = new();
        MatchView? view = _match?.LastView;
        if (view == null)
        {
            return only;
        }

        foreach (EntityId id in _selection.SelectedUnitIds)
        {
            if (view.TryGetUnit(id, out UnitView unit) && unit.Definition == type)
            {
                only.Add(id);
            }
        }

        return only;
    }
}
