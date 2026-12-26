using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>
/// One Good in the Market panel, authored in market_row.tscn: its price and where that is going, its past prices, its Shelf and what the
/// player has of it, or for a Spectator what every Side has. Clicking it opens the Good's panel.
/// </summary>
public sealed partial class MarketRow : Button
{
    [Export] private Control _content = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _name = null!;
    [Export] private Label _price = null!;
    [Export] private TrendMark _trend = null!;
    [Export] private PriceGraph _graph = null!;
    [Export] private ShelfBar _shelf = null!;
    [Export] private Container _stocks = null!;
    [Export] private Label _stock = null!;
    [Export] private Label _line = null!;

    private readonly List<Label> _stockLabels = [];
    private MarketGood? _shown;

    /// <summary>How wide and high it must be to show everything; a Button doesn't ask that of what is in it.</summary>
    public Vector2 ContentSize => _content.GetCombinedMinimumSize() + new Vector2(_content.OffsetLeft - _content.OffsetRight, 0f);

    public Label NameLabel => _name;
    public Label PriceLabel => _price;

    /// <summary>What each Side it shows has, in Seat order.</summary>
    public IReadOnlyList<Label> StockLabels => _stockLabels;

    /// <summary>The mark that a Side it shows has an automatic line on the Good.</summary>
    public Label LineMark => _line;

    public override void _Ready()
    {
        _stockLabels.Add(_stock);
        UiKit.AddTooltip(this, Tooltip);
    }

    public void ShowGood(MarketGood good, bool isSelected)
    {
        _shown = good;
        _icon.Texture = good.Look?.Icon;
        UiKit.SetText(_name, good.Name);
        UiKit.SetText(_price, CreditsText.Exact(good.Shown.Price));
        _trend.Trend = good.Trend;
        string variation = isSelected ? UiStyles.MarketRowSelectedButton : UiStyles.MarketRowButton;
        if (ThemeTypeVariation != variation)
        {
            ThemeTypeVariation = variation;
        }

        _graph.ShowPrices(good.Shown.History, good.Shown.Price, good.Economy.PriceSamples);
        _shelf.ShowShelf(good.Shown.Shelf, good.Good.NormalShelf);
        ShowStocks(good);
        UiKit.SetText(_line, good.Sides.Any(side => good.LinesOf(side) != null) ? "•" : string.Empty);
    }

    private void ShowStocks(MarketGood good)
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
                _stockLabels[i].SelfModulate = good.IsOwn ? Colors.White : SidePaletteResource.Default.Of(side.Side).Colour;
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
