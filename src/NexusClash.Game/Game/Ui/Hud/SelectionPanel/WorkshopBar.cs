using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Research;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// How the player's own building works beyond its recipe, authored in workshop_bar.tscn: a long shift, Tools, and being made Bigger or
/// Cleaner, one of the two, and stilts where its ground closes by a clock. It shows only in a Match mode with these rules, for a building that has any of them.
/// </summary>
public sealed partial class WorkshopBar : VBoxContainer
{
    [Export] private UiButton _longShiftButton = null!;
    [Export] private UiButton _toolsButton = null!;
    [Export] private UiButton _biggerButton = null!;
    [Export] private UiButton _cleanerButton = null!;
    [Export] private UiButton _stiltsButton = null!;
    [Export] private Label _status = null!;

    private BuildingView? _building;
    private MatchController? _match;
    private WorkshopsRecord? _rules;

    public UiButton LongShiftButton => _longShiftButton;
    public UiButton ToolsButton => _toolsButton;
    public UiButton StiltsButton => _stiltsButton;
    public string StatusText => Visible && _status.Visible ? _status.Text : string.Empty;

    /// <summary>The button that has the building made <paramref name="upgrade"/>.</summary>
    public UiButton ButtonOf(UpgradeKind upgrade) => upgrade == UpgradeKind.Cleaner ? _cleanerButton : _biggerButton;

    public override void _Ready()
    {
        UiKit.AddTooltip(_longShiftButton, () => new TooltipContent
        {
            Title = "Long shift",
            Body = $"The crew works {Percent(_rules?.LongShiftSpeed)}% faster until you end it. After that each of them rests for as long as they overworked, in here or elsewhere. A fresh crew works at once.",
        });
        UiKit.AddTooltip(_toolsButton, () => new TooltipContent
        {
            Title = ToolsName,
            Body = $"Haulers bring {ToolsName} to the In-tray, and the building works {Percent(_rules?.ToolsSpeed)}% faster with them. One lasts for {_rules?.BatchesPerTools} batches. It works on without.",
        });
        UiKit.AddTooltip(_biggerButton, () => new TooltipContent
        {
            Title = Greater?.DisplayName ?? "Make Bigger",
            Body = Greater is GreatStudyDefinition greater ? $"{greater.Describe()} Nobody studies there meanwhile. Can't be undone.\n{CostText(UpgradeKind.Bigger)}"
                : Shelter is ShelterRecord shelter ? $"{shelter.BiggerPlaces} places in a Storm instead of {shelter.Places}. It stays open meanwhile. Can't be undone.\n{CostText(UpgradeKind.Bigger)}"
                : $"×{_rules?.Bigger?.Times} in and out, ×{_rules?.Bigger?.CrewTimes} places for a crew. It doesn't run without power any more. Can't be undone, and rules out Cleaner.\n{CostText(UpgradeKind.Bigger)}",
            Warning = LockTextOf(UpgradeKind.Bigger),
        });
        UiKit.AddTooltip(_cleanerButton, () => new TooltipContent
        {
            Title = "Make Cleaner",
            Body = $"No waste, and one fuel less in every {_rules?.Cleaner?.FuelSavedEvery} batches. As fast as before. Can't be undone, and rules out Bigger.\n{CostText(UpgradeKind.Cleaner)}",
            Warning = LockTextOf(UpgradeKind.Cleaner),
        });
        UiKit.AddTooltip(_stiltsButton, () => new TooltipContent
        {
            Title = "Put on stilts",
            Body = $"It works on while the ground under it is closed, but not in a {_match?.Config.PlayedGround?.StormText}. Can't be undone.\nCosts {_match?.Config.Goods.FormatMissing(Stilts?.Cost ?? [], default)}. Closed for {Stilts?.Seconds}s.",
        });
    }

    /// <summary>Shows what the player can do about <paramref name="building"/> when they <paramref name="controls"/> it; hides for one without any of this.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (!controls || match?.Definitions is not MatchDefinitions definitions
            || definitions.ModeOrDefault(match.Config.Mode) is not { } mode || (mode.Workshops == null && match.Config.PlayedGround == null && !definitions.CanBeBigger(building.Definition, mode)))
        {
            Clear();
            return;
        }

        (_building, _match, _rules) = (building, match, mode.Workshops);
        WorkshopView? now = building.Detail?.Workshop;
        ShowToggle(_longShiftButton, now?.CanOverwork == true, now?.IsLongShift == true);
        _toolsButton.Text = ToolsName;
        ShowToggle(_toolsButton, now?.CanUseTools == true, now?.UsesTools == true);
        string status = WorkshopText.Of(now, building.Detail?.Interior, ToolsName);
        UiKit.SetActive(_status, status.Length > 0);
        UiKit.SetText(_status, status);
        ShowUpgrade(_biggerButton, UpgradeKind.Bigger, building.Upgrade == null && definitions.CanBeBigger(building.Definition, mode));
        _biggerButton.Text = Greater?.DisplayName ?? "Make Bigger";
        ShowUpgrade(_cleanerButton, UpgradeKind.Cleaner, building.Upgrade == null && definitions.CanBeCleaner(building.Definition, mode));
        bool canStand = Stilts is StiltsRecord stilts && !building.Conditions.HasFlag(BuildingConditionFlags.OnStilts)
            && match.Map?.Terrain is MapTerrain terrain && terrain.IsClosedAt(building.Position, stilts.Withstands);
        UiKit.SetActive(_stiltsButton, canStand);
        _stiltsButton.Interactable = canStand && !building.Conditions.HasFlag(BuildingConditionFlags.OnClosedGround) && match.LastView?.SideOf(building.Side)?.Goods is GoodAmounts stored && stored.Covers(Stilts!.Cost);
        UiKit.SetActive(this, now != null || _biggerButton.Visible || _cleanerButton.Visible || canStand);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        (_building, _match) = (null, null);
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the Long shift button.</summary>
    public void OnLongShiftPressed()
    {
        if (_building is { Detail.Workshop: WorkshopView now } building)
        {
            HudOrders.Give(this, _match, MatchOrder.SetLongShift(building.Side, building.Id, !now.IsLongShift));
        }
    }

    /// <summary>Connected to the Tools button.</summary>
    public void OnToolsPressed()
    {
        if (_building is { Detail.Workshop: WorkshopView now } building)
        {
            HudOrders.Give(this, _match, MatchOrder.SetTools(building.Side, building.Id, !now.UsesTools));
        }
    }

    /// <summary>Connected to the two upgrade buttons, each bound to its <see cref="UpgradeKind"/>.</summary>
    public void OnUpgradePressed(int upgrade)
    {
        if (_building is BuildingView building)
        {
            HudOrders.Give(this, _match, (UpgradeKind)upgrade == UpgradeKind.Cleaner
                ? MatchOrder.MakeCleaner(building.Side, building.Id)
                : MatchOrder.MakeBigger(building.Side, building.Id));
        }
    }

    /// <summary>Connected to the Stilts button.</summary>
    public void OnStiltsPressed()
    {
        if (_building is BuildingView building)
        {
            HudOrders.Give(this, _match, MatchOrder.PutOnStilts(building.Side, building.Id));
        }
    }

    private StiltsRecord? Stilts => _match?.Config?.PlayedEnvironmentRecord.TimedGround?.Stilts;

    private string ToolsName => _rules?.Tools is DefinitionId tools ? (_match?.Config?.Goods ?? MatchGoods.Shipped).GetDisplayName(tools) : "Tools";

    private static void ShowToggle(UiButton button, bool isOffered, bool isOn)
    {
        UiKit.SetActive(button, isOffered);
        button.ThemeTypeVariation = isOn ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
    }

    private void ShowUpgrade(UiButton button, UpgradeKind upgrade, bool isOffered)
    {
        UiKit.SetActive(button, isOffered);
        button.Interactable = isOffered && LockTextOf(upgrade) == null && _match!.LastView?.SideOf(_building!.Side)?.Goods is GoodAmounts stored && stored.Covers(CostOf(upgrade));
    }

    /// <summary>What the building has for people in a Storm when that is what grows; null for a workshop.</summary>
    private ShelterRecord? Shelter => _building is BuildingView building ? _match?.Definitions?.GetBuilding(building.Definition).Shelter : null;

    /// <summary>What it becomes when it is a place to study in; null for any other.</summary>
    private GreatStudyDefinition? Greater => _building is BuildingView building ? _match?.Config.Buildings.Find(building.Definition)?.GreatStudy : null;

    /// <summary>"Needs Town"; null once the Side may do it.</summary>
    private string? LockTextOf(UpgradeKind upgrade) => Shelter == null && _building is BuildingView building ? _match?.LockTextOf(building.Side, Greater != null ? BuildRights.GreatStudyHall : BuildRights.IdOf(upgrade), place: building.Position) : null;

    private GoodAmounts CostOf(UpgradeKind upgrade)
    {
        if (_building is not BuildingView building || _match?.Definitions?.GetBuilding(building.Definition) is not BuildingRecord record)
        {
            return [];
        }

        if (record.Shelter is ShelterRecord shelter)
        {
            return shelter.BiggerCost;
        }

        if (record.Study?.Greater is GreatStudyRecord greater)
        {
            return greater.Cost;
        }

        return (upgrade == UpgradeKind.Cleaner ? _rules?.Cleaner?.GoodsFor(record) : _rules?.Bigger?.GoodsFor(record)) ?? [];
    }

    /// <summary>"Costs 60 Wood + 40 Ore from its Depot, closed for 60s".</summary>
    private string CostText(UpgradeKind upgrade) => Greater is GreatStudyDefinition greater ? $"Costs {_match?.Config.Goods.FormatMissing(CostOf(upgrade), default)}. Takes {greater.Seconds}s."
        : Shelter is ShelterRecord shelter ? $"Costs {_match?.Config.Goods.FormatMissing(shelter.BiggerCost, default)}. Takes {shelter.BiggerSeconds}s."
        : $"Costs {_match?.Config.Goods.FormatMissing(CostOf(upgrade), default)}. Closed for {(upgrade == UpgradeKind.Cleaner ? _rules?.Cleaner?.Seconds : _rules?.Bigger?.Seconds)}s.";

    private static int Percent(float? factor) => Mathf.RoundToInt(((factor ?? 1f) - 1f) * 100f);
}
