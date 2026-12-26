using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// What a home of the player's own can be made, authored in home_bar.tscn: a button for each upgrade of the Match mode, of which it gets one. While its Goods are
/// being brought the bar says how much is there, and the button calls it off. It hides once the upgrade is under way, and for any other building.
/// </summary>
public sealed partial class HomeBar : VBoxContainer
{
    [Export] private UiButton[] _buttons = [];
    [Export] private Label _status = null!;

    private BuildingView? _building;
    private MatchController? _match;
    private HomeUpgradeDefinition[] _upgrades = [];

    public string StatusText => _status.IsVisibleInTree() ? _status.Text : string.Empty;

    /// <summary>The button of <paramref name="kind"/>; null when the mode has no such upgrade.</summary>
    public UiButton? ButtonOf(UpgradeKind kind) => System.Array.FindIndex(_upgrades, upgrade => upgrade.Kind == kind) is >= 0 and int index ? _buttons[index] : null;

    public override void _Ready()
    {
        for (int i = 0; i < _buttons.Length; i++)
        {
            int index = i;
            UiKit.AddTooltip(_buttons[i], () => Tooltip(index));
        }
    }

    /// <summary>Shows what can be made of <paramref name="building"/> when the player <paramref name="controls"/> it; hides for one that is no home or has its upgrade.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (!controls || building.Upgrade != null || building.Detail?.Home is not HomeView home || match == null)
        {
            Clear();
            return;
        }

        (_building, _match, _upgrades) = (building, match, HomeText.UpgradesIn(match.Config));
        for (int i = 0; i < _buttons.Length; i++)
        {
            bool isPlanned = i < _upgrades.Length && _upgrades[i].Kind == home.Planned;
            UiKit.SetActive(_buttons[i], i < _upgrades.Length && (home.Planned == UpgradeKind.None || isPlanned));
            if (i < _upgrades.Length)
            {
                _buttons[i].Text = isPlanned ? $"Call off: {_upgrades[i].DisplayName}" : _upgrades[i].DisplayName;
                _buttons[i].ThemeTypeVariation = isPlanned ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
                _buttons[i].Interactable = isPlanned || LockText(_upgrades[i]) == null;
            }
        }

        string status = HomeText.Find(home.Planned, match.Config) is HomeUpgradeDefinition planned ? BroughtText(planned) : string.Empty;
        UiKit.SetActive(_status, status.Length > 0);
        UiKit.SetText(_status, status);
        UiKit.SetActive(this, _upgrades.Length > 0);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        (_building, _match) = (null, null);
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the buttons in home_bar.tscn, each bound to its place.</summary>
    public void OnUpgradePressed(int index)
    {
        if (_building is { Detail.Home: HomeView home } building && index < _upgrades.Length)
        {
            HudOrders.Give(this, _match, home.Planned == UpgradeKind.None
                ? MatchOrder.UpgradeHome(building.Side, building.Id, _upgrades[index].Kind)
                : MatchOrder.CancelHomeUpgrade(building.Side, building.Id));
        }
    }

    /// <summary>"Upper floor: haulers bring 12/20 Planks, 0/5 Metal".</summary>
    private string BroughtText(HomeUpgradeDefinition planned)
    {
        GoodAmounts brought = _building?.StoreFor(StoreRole.Bill)?.Held ?? [];
        MatchGoods goods = _match!.Config.Goods;
        return $"{planned.DisplayName}: haulers bring " + string.Join(", ", _match.Config.CostHere(planned.ToRecord().Cost).Select(due => $"{brought[due.Good]}/{due.Amount} {goods.GetDisplayName(due.Good)}"));
    }

    private string? LockText(HomeUpgradeDefinition upgrade) => _match!.LockTextOf(_building!.Side, BuildRights.IdOf(upgrade.Kind), place: _building.Position);

    private TooltipContent Tooltip(int index)
    {
        if (_building?.Detail?.Home is not HomeView home || _match == null || index >= _upgrades.Length)
        {
            return new TooltipContent();
        }

        HomeUpgradeDefinition upgrade = _upgrades[index];
        return home.Planned != UpgradeKind.None
            ? new TooltipContent { Title = $"Call off: {upgrade.DisplayName}", Body = "What was brought goes back into your stores, and you can choose again." }
            : new TooltipContent
            {
                Title = upgrade.DisplayName,
                Body = $"{upgrade.Describe()} A House gets one upgrade, and it can't be undone.\nHaulers bring {_match.Config.Goods.Format(_match.Config.CostHere(upgrade.ToRecord().Cost))}, then it takes {upgrade.Seconds}s. People go on living here.",
                Warning = LockText(upgrade)!,
            };
    }
}
