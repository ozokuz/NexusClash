using System;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>One Good in the Market panel, authored in market_row.tscn: its price, its Shelf, what the player has of it, and buttons to sell and buy 1 or 10.</summary>
public sealed partial class MarketRow : Node
{
    private const int Few = 1;
    private const int Many = 10;

    [Export] private TextureRect _icon = null!;
    [Export] private Label _name = null!;
    [Export] private Label _price = null!;
    [Export] private Label _shelf = null!;
    [Export] private Label _stock = null!;
    [Export] private UiButton _sellMany = null!;
    [Export] private UiButton _sellFew = null!;
    [Export] private UiButton _buyFew = null!;
    [Export] private UiButton _buyMany = null!;

    /// <summary>Raised with how many the player wants to buy, or to sell when it is below 0.</summary>
    public event Action<int>? TradeAsked;

    public Label PriceLabel => _price;
    public Label ShelfLabel => _shelf;
    public Label StockLabel => _stock;
    public UiButton BuyFewButton => _buyFew;
    public UiButton BuyManyButton => _buyMany;
    public UiButton SellFewButton => _sellFew;
    public UiButton SellManyButton => _sellMany;

    public override void _Ready()
    {
        _sellMany.Pressed += () => TradeAsked?.Invoke(-Many);
        _sellFew.Pressed += () => TradeAsked?.Invoke(-Few);
        _buyFew.Pressed += () => TradeAsked?.Invoke(Few);
        _buyMany.Pressed += () => TradeAsked?.Invoke(Many);
    }

    /// <summary>
    /// Shows <paramref name="shown"/> to a player with <paramref name="stock"/> of it, <paramref name="room"/> for each Good and
    /// <paramref name="books"/>;
    /// stock and books are null for a viewer who has no Side to trade for, who sees no buttons.
    /// </summary>
    public void ShowGood(MarketGoodView shown, GoodRecord good, GoodDefinition? look, EconomyRecord economy, int? stock, int room, SideBooksView? books)
    {
        _icon.Texture = look?.Icon;
        UiKit.SetText(_name, look?.DisplayName ?? shown.Good.Value);
        UiKit.SetText(_price, CreditsText.Exact(shown.Price));
        UiKit.SetText(_shelf, shown.Shelf.ToString());
        UiKit.SetText(_stock, stock is int own ? $"{own}/{room}" : string.Empty);
        ShowBuy(_buyFew, Few);
        ShowBuy(_buyMany, Many);
        ShowSell(_sellFew, Few);
        ShowSell(_sellMany, Many);

        void ShowBuy(UiButton button, int amount)
        {
            Credits cost = MarketPrices.CostOf(good, shown.Shelf, amount);
            UiKit.SetActive(button, books != null);
            button.Interactable = books != null && amount <= shown.Shelf && amount + stock <= room && cost <= books.Credits;
            button.TooltipText = $"Buy {amount} for {CreditsText.Exact(cost)} Credits";
        }

        void ShowSell(UiButton button, int amount)
        {
            UiKit.SetActive(button, books != null);
            button.Interactable = books != null && stock >= amount;
            button.TooltipText = $"Sell {amount} for {CreditsText.Exact(MarketPrices.EarnedBy(good, shown.Shelf, amount, economy.SaleFeePerMille))} Credits";
        }
    }
}
