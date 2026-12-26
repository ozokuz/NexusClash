using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// Who hauls, authored in hauling_bar.tscn: for the player's own HQ or Depot how many Workers near it haul for it, and for what gets Goods
/// the one First call flag. For a building nobody hauls for it says why. It shows only in a Match mode without a Stockpile.
/// </summary>
public sealed partial class HaulingBar : VBoxContainer
{
    [Export] private Control _haulers = null!;
    [Export] private Label _haulersLabel = null!;
    [Export] private UiButton _fewerButton = null!;
    [Export] private UiButton _moreButton = null!;
    [Export] private Label _statusLabel = null!;
    [Export] private UiButton _firstCallButton = null!;
    [Export] private UiButton _frontButton = null!;

    private BuildingView? _building;
    private MatchController? _match;

    public bool IsShown => Visible;
    public string HaulersText => _haulers.Visible ? _haulersLabel.Text : string.Empty;
    public string StatusText => _statusLabel.Visible ? _statusLabel.Text : string.Empty;
    public UiButton FewerButton => _fewerButton;
    public UiButton MoreButton => _moreButton;
    public UiButton FirstCallButton => _firstCallButton;
    public UiButton FrontButton => _frontButton;

    public override void _Ready()
    {
        UiKit.AddTooltip(_haulers, () => new TooltipContent
        {
            Title = "Haulers",
            Body = "Idle Workers near it who carry Goods between the buildings in its circle. Give one another Order and it leaves.",
        });
        UiKit.AddTooltip(_firstCallButton, () => new TooltipContent
        {
            Title = "First call",
            Body = "Haulers fill this building before any other. Only one building has the flag.",
        });
        UiKit.AddTooltip(_frontButton, () => new TooltipContent
        {
            Title = "Front",
            Body = "Haulers fill this Depot with what your fighters fire and eat before anything else, also from another Depot near it. Fighters near it fill their Packs here.",
        });
    }

    /// <summary>Shows who hauls for <paramref name="building"/> when it is one the player <paramref name="controls"/>; hides without anything to say.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (!controls || match?.StoreRules is not { } rules || building.Detail is not BuildingDetail detail || (detail.Haulers == null && detail.Hauling == null))
        {
            Clear();
            return;
        }

        (_building, _match) = (building, match);
        UiKit.SetActive(_haulers, detail.Haulers != null);
        if (detail.Haulers is HaulersView haulers)
        {
            UiKit.SetText(_haulersLabel, $"{haulers.Wanted} {(haulers.Wanted == 1 ? "hauler" : "haulers")}");
            _fewerButton.Interactable = haulers.Wanted > 0;
            _moreButton.Interactable = haulers.Wanted < rules.MaxHaulers;
        }

        string status = detail.Haulers is { } own ? HaulingText.Of(own)
            : detail.Standstill != null ? string.Empty // The chain of reasons says it.
            : HaulingText.Of(detail.Hauling, NameOf(match, detail.Hauling));
        UiKit.SetText(_statusLabel, status);
        UiKit.SetActive(_statusLabel, status.Length > 0);

        UiKit.SetActive(_firstCallButton, building.Stores.Any(store => store.Role is StoreRole.InTray or StoreRole.Site));
        _firstCallButton.Text = detail.HasFirstCall ? "Has First call" : "Give First call";
        _firstCallButton.ThemeTypeVariation = detail.HasFirstCall ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        UiKit.SetActive(_frontButton, detail.IsFront != null);
        _frontButton.Text = detail.IsFront == true ? "At the Front" : "Set to Front";
        _frontButton.ThemeTypeVariation = detail.IsFront == true ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        UiKit.SetActive(this, true);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        (_building, _match) = (null, null);
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the buttons round the number of haulers, bound to -1 and 1.</summary>
    public void OnHaulersPressed(int by)
    {
        if (_building is { Detail.Haulers: HaulersView haulers } building)
        {
            HudOrders.Give(this, _match, MatchOrder.SetHaulers(building.Side, building.Id, haulers.Wanted + by));
        }
    }

    /// <summary>Connected to the First call button: takes the flag here, or puts it down when it is here already.</summary>
    public void OnFirstCallPressed()
    {
        if (_building is { Detail: BuildingDetail detail } building)
        {
            HudOrders.Give(this, _match, MatchOrder.SetFirstCall(building.Side, building.Id, !detail.HasFirstCall));
        }
    }

    /// <summary>Connected to the Front button: sets the Depot to Front, or back.</summary>
    public void OnFrontPressed()
    {
        if (_building is { Detail.IsFront: bool isFront } building)
        {
            HudOrders.Give(this, _match, MatchOrder.SetFront(building.Side, building.Id, !isFront));
        }
    }

    private static string NameOf(MatchController match, HaulingView? hauling) =>
        hauling != null && match.LastView?.TryGetBuilding(hauling.Depot, out BuildingView depot) == true ? match.Config.Buildings.GetDisplayName(depot.Definition) : "Depot";
}
