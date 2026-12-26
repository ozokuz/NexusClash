using System;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Trade;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>The deals at the player's own Market Post, authored in market_post_bar.tscn, with a button that opens the trade panel. It shows for nothing else.</summary>
public sealed partial class MarketPostBar : VBoxContainer
{
    [Export] private Label _deals = null!;
    [Export] private UiButton _tradeButton = null!;

    /// <summary>Raised when the player asks for the trade panel.</summary>
    public event Action? TradeAsked;

    public string DealsText => _deals.Text;
    public UiButton TradeButton => _tradeButton;

    /// <summary>Shows the deals at <paramref name="building"/> when it is a Market Post the player <paramref name="controls"/>.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (!controls || match?.Config.Buildings.Find(building.Definition) is not { IsMarketPost: true } || match.LastView?.SideOf(building.Side)?.Offers is not OffersView offers)
        {
            Clear();
            return;
        }

        DealView[] here = [.. offers.Deals.Where(deal => deal.Place == building.Id && !deal.IsDriver)];
        UiKit.SetText(_deals, here.Length == 0 ? "None. Other Sides can bring Goods here for yours, and yours wait on the counter for them."
            : string.Join('\n', here.Select(deal => $"{SideNames.Of(deal.Other)}: {OffersText.State(deal, match.Config.Goods)}")));
        UiKit.SetActive(this, true);
    }

    public void Clear() => UiKit.SetActive(this, false);

    /// <summary>Connected in market_post_bar.tscn.</summary>
    public void OnTradePressed() => TradeAsked?.Invoke();
}
