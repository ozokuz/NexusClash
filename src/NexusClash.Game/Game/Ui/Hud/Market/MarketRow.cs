using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>
/// One Good in a <see cref="MarketList"/>: its price and where that is going and what the player has of it, or for a Spectator what every Side has. In the full Market, authored in
/// market_row.tscn, also its past prices, its Shelf and its star; in the small one, authored in small_market_row.tscn, buttons to sell and buy. Clicking the row opens the Good's panel.
/// </summary>
public sealed partial class MarketRow : Button
{
    private const float UnstarredAlpha = 0.45f;

    [Export] private Control _content = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _name = null!;
    [Export] private Label _price = null!;
    [Export] private TrendMark _trend = null!;
    [Export] private PriceGraph? _graph;
    [Export] private ShelfBar? _shelf;
    [Export] private Container _stocks = null!;
    [Export] private Label _stock = null!;
    [Export] private Label? _line;
    [Export] private TextureButton? _star;
    [Export] private UiButton? _sell;
    [Export] private UiButton? _buy;

    private readonly List<Label> _stockLabels = [];
    private MarketGood? _shown;
    private bool _isStarred;

    /// <summary>How wide and high it must be to show everything; a Button doesn't ask that of what is in it.</summary>
    public Vector2 ContentSize => _content.GetCombinedMinimumSize() + new Vector2(_content.OffsetLeft - _content.OffsetRight, 0f);

    /// <summary>Raised to buy so many, or to sell them when it is below 0.</summary>
    public event Action<MarketGood, int>? TradeAsked;

    /// <summary>Raised to have the Good in the small Market, or out of it.</summary>
    public event Action<DefinitionId>? StarAsked;

    /// <summary>The Good it shows.</summary>
    public DefinitionId? Good => _shown?.Id;

    public TextureButton? StarButton => _star;
    public UiButton? SellButton => _sell;
    public UiButton? BuyButton => _buy;

    public Label NameLabel => _name;
    public Label PriceLabel => _price;

    /// <summary>What each Side it shows has, in Seat order.</summary>
    public IReadOnlyList<Label> StockLabels => _stockLabels;

    /// <summary>The mark that a Side it shows has an automatic line on the Good.</summary>
    public Label? LineMark => _line;

    public override void _Ready()
    {
        _stockLabels.Add(_stock);
        UiKit.AddTooltip(this, Tooltip);
        if (_star != null)
        {
            _star.Pressed += () => StarAsked?.Invoke(_shown!.Id);
            UiKit.AddTooltip(_star, () => new TooltipContent
            {
                Title = _isStarred ? "In the small Market" : "Put it in the small Market",
                Body = "The small Market shows the Goods with a star. Your choice is kept for this Faction.",
            });
        }

        ReadyTrade(_sell, -1, "Sell 1");
        ReadyTrade(_buy, 1, "Buy 1");
    }

    private void ReadyTrade(UiButton? button, int way, string title)
    {
        if (button == null)
        {
            return;
        }

        button.Pressed += () => TradeAsked?.Invoke(_shown!, way * AmountHeld());
        UiKit.AddTooltip(button, () => new TooltipContent
        {
            Title = title,
            Body = _shown == null ? string.Empty
                : $"{(way > 0 ? $"It costs {CreditsText.Exact(_shown.CostOf(MarketTrade.Few))}." : $"It brings {CreditsText.Exact(_shown.EarnedBy(MarketTrade.Few))}.")}{TenText()}",
        });

        string TenText() => ControlBindings.Current.Label(GameActions.AddModifier) is { Length: > 0 } key
            ? $" With {key} held, {MarketTrade.Many} {(way > 0 ? $"cost {CreditsText.Exact(_shown!.CostOf(MarketTrade.Many))}" : $"bring {CreditsText.Exact(_shown!.EarnedBy(MarketTrade.Many))}")}."
            : string.Empty;
    }

    private static int AmountHeld() => ControlBindings.Current.IsHeld(GameActions.AddModifier) ? MarketTrade.Many : MarketTrade.Few;

    public void ShowGood(MarketGood good, bool isSelected, bool isStarred)
    {
        (_shown, _isStarred) = (good, isStarred);
        _icon.Texture = good.Look?.Icon;
        UiKit.SetText(_name, good.Name);
        UiKit.SetText(_price, CreditsText.Exact(good.Shown.Price));
        _trend.Trend = good.Trend;
        string variation = isSelected ? UiStyles.MarketRowSelectedButton : UiStyles.MarketRowButton;
        if (ThemeTypeVariation != variation)
        {
            ThemeTypeVariation = variation;
        }

        ShowInk(isSelected);

        _graph?.ShowPrices(good.Shown.History, good.Shown.Price, good.Economy.PriceSamples);
        _shelf?.ShowShelf(good.Shown.Shelf, good.Good.NormalShelf);
        ShowStocks(good, isSelected);
        if (_line != null)
        {
            UiKit.SetText(_line, good.Sides.Any(side => good.LinesOf(side) != null) ? "•" : string.Empty);
        }

        if (_star != null)
        {
            _star.SelfModulate = isStarred ? isSelected ? UiTheme.OnRow : UiTheme.Attention : (isSelected ? UiTheme.OnRow : UiTheme.TextMuted) with { A = UnstarredAlpha };
        }

        if (_sell != null && _buy != null)
        {
            UiKit.SetActive(_sell, good.IsOwn);
            UiKit.SetActive(_buy, good.IsOwn);
            _sell.Interactable = good.CanTrade(-MarketTrade.Few);
            _buy.Interactable = good.CanTrade(MarketTrade.Few);
        }
    }

    /// <summary>A selected row is light, so what stands on it is dark.</summary>
    private void ShowInk(bool isSelected)
    {
        string text = (isSelected ? UiTextStyle.SmallBoldOnRow : UiTextStyle.SmallBold).Variation;
        foreach (Label label in (IEnumerable<Label>)[_name, _price, .. _stockLabels])
        {
            if (label.ThemeTypeVariation != text)
            {
                label.ThemeTypeVariation = text;
            }
        }

        _trend.IsOnRow = isSelected;
        if (_graph != null && _shelf != null)
        {
            _graph.IsOnRow = _shelf.IsOnRow = isSelected;
        }
    }

    private void ShowStocks(MarketGood good, bool isSelected)
    {
        while (_stockLabels.Count < good.Sides.Count)
        {
            var more = (Label)_stock.Duplicate();
            _stocks.AddChild(more);
            _stockLabels.Add(more);
        }

        for (int i = 0; i < _stockLabels.Count; i++)
        {
            UiKit.SetActive(_stockLabels[i], i < good.Sides.Count);
            if (i < good.Sides.Count)
            {
                SideView side = good.Sides[i];
                UiKit.SetText(_stockLabels[i], good.StockOf(side).ToString());
                _stockLabels[i].SelfModulate = good.IsOwn ? Colors.White : isSelected ? UiTheme.OnRowOf(SidePaletteResource.Default.Of(side.Side).Colour) : UiTheme.SideInk(SidePaletteResource.Default.Of(side.Side).Colour);
            }
        }
    }

    private TooltipContent Tooltip() => new()
    {
        Title = _shown?.Name ?? string.Empty,
        Body = _shown == null ? string.Empty
            : $"{_shown.Look?.Use} The Exchange has {_shown.Shown.Shelf}{(_shown.Shown.Lent > 0 ? $", and {_shown.Shown.Lent} more are lent or expected, which count for its price" : string.Empty)}. With {_shown.Good.NormalShelf} on its Shelf one costs {_shown.Good.Price} Credits: more when there are fewer, less when there are more.",
    };
}
