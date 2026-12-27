using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>
/// The panel of the Good picked on the Market, authored in market_good_panel.tscn: buttons to sell and buy 1 or 10 of it with what that
/// brings and costs, what the last trade really came to, and its two automatic lines. A Spectator reads every Side's lines there instead.
/// </summary>
public sealed partial class MarketGoodPanel : Node
{
    public const int Few = 1;
    public const int Many = 10;

    private const string TraderKeys = "Up/Down: Good.  Left/Right: sell, buy 1, {key:modifier_add} 10.  Enter: lines.  Esc: leave.";
    private const string SpectatorKeys = "Up/Down: Good.  Esc: leave.";

    [Export] private Control _panel = null!;
    [Export] private Label _title = null!;
    [Export] private Label _range = null!;
    [Export] private UiButton _close = null!;
    [Export] private Control _trades = null!;
    [Export] private UiButton _sellMany = null!;
    [Export] private UiButton _sellFew = null!;
    [Export] private UiButton _buyFew = null!;
    [Export] private UiButton _buyMany = null!;
    [Export] private Label _sums = null!;
    [Export] private Label _slip = null!;

    /// <summary>How much worse than the sum shown a trade may come to when the Order arrives, in thousandths; beyond that the player is asked again.</summary>
    [Export] private int _priceRoomPerMille;

    [Export] private MarketLineRow _sellLine = null!;
    [Export] private MarketLineRow _buyLine = null!;
    [Export] private Label _sideLines = null!;
    [Export] private UiKeyedText _keys = null!;
    [Export] private BrokerRow _broker = null!;

    private DefinitionId? _good;
    private MarketGood? _shown;

    /// <summary>Raised with an Order the player gave here.</summary>
    public event Action<Func<SideId, MatchOrder>>? OrderAsked;

    public event Action? CloseAsked;

    public Control Panel => _panel;
    public Label TitleLabel => _title;
    public UiButton BuyFewButton => _buyFew;
    public UiButton BuyManyButton => _buyMany;
    public UiButton SellFewButton => _sellFew;
    public UiButton SellManyButton => _sellMany;
    public MarketLineRow SellLine => _sellLine;
    public MarketLineRow BuyLine => _buyLine;

    /// <summary>What the Broker's Office offers for the Good.</summary>
    public BrokerRow Broker => _broker;

    /// <summary>Every Side's lines on the Good for a Spectator, and those of the rivals a player reads.</summary>
    public Label SideLinesLabel => _sideLines;

    public bool IsTyping => _sellLine.IsTyping || _buyLine.IsTyping;

    public override void _Ready()
    {
        _close.Pressed += () => CloseAsked?.Invoke();
        _sellMany.Pressed += () => Trade(-Many);
        _sellFew.Pressed += () => Trade(-Few);
        _buyFew.Pressed += () => Trade(Few);
        _buyMany.Pressed += () => Trade(Many);
        ReadySends();
        _broker.OrderAsked += order => Ask(order);
        _sellLine.Changed += line => Ask((side, good) =>
            line is (int keep, Credits above) ? MatchOrder.SetSellLine(side, good, keep, above) : MatchOrder.ClearSellLine(side, good));
        _buyLine.Changed += line => Ask((side, good) =>
            line is (int upTo, Credits below) ? MatchOrder.SetBuyLine(side, good, upTo, below) : MatchOrder.ClearBuyLine(side, good));

        // Tab goes round the four fields and never out to the rest of the HUD.
        LineEdit[] fields = [_sellLine.AmountField, _sellLine.PriceField, _buyLine.AmountField, _buyLine.PriceField];
        for (int i = 0; i < fields.Length; i++)
        {
            NodePath next = fields[i].GetPathTo(fields[(i + 1) % fields.Length]);
            NodePath previous = fields[i].GetPathTo(fields[(i + fields.Length - 1) % fields.Length]);
            (fields[i].FocusNext, fields[i].FocusNeighborBottom) = (next, next);
            (fields[i].FocusPrevious, fields[i].FocusNeighborTop) = (previous, previous);
        }
    }

    /// <summary>
    /// Asks for <paramref name="amount"/> to be bought, or sold when it is below 0, unless its button is greyed out. Where a Scheme or a shock can move the price, only near the one shown.
    /// </summary>
    public void Trade(int amount)
    {
        UiButton button = amount switch { Few => _buyFew, Many => _buyMany, -Few => _sellFew, _ => _sellMany };
        if (!button.Disabled && _shown is MarketGood shown)
        {
            const long PerMille = 1000;
            Credits most = new(shown.CostOf(Math.Max(amount, 0)).Hundredths * (PerMille + _priceRoomPerMille) / PerMille);
            Credits least = new(shown.EarnedBy(Math.Max(-amount, 0)).Hundredths * (PerMille - _priceRoomPerMille) / PerMille);
            if (shown.Economy is { Schemes: null, Shocks: null })
            {
                (most, least) = (default, default);
            }

            Ask((side, good) => amount > 0 ? MatchOrder.BuyGood(side, good, amount, most) : MatchOrder.SellGood(side, good, -amount, least));
        }
    }

    /// <summary>What the last trade by hand really cost or brought; empty before one.</summary>
    public string SlipText => _slip.Visible ? _slip.Text : string.Empty;

    /// <summary>Writes the slip of a trade of the shown Good: what <paramref name="order"/> really came to. Null for no trade.</summary>
    public void ShowSlip(MatchOrder? order, Credits sum)
    {
        bool isShown = order != null && order.Definition == _good && _shown != null;
        UiKit.SetActive(_slip, isShown);
        if (isShown)
        {
            UiKit.SetText(_slip, $"{(order!.Kind == MatchOrderKind.BuyGood ? "Bought" : "Sold")} {order.Value} {_shown!.Name} for {CreditsText.Exact(sum)}");
        }
    }

    /// <summary>Puts the keyboard in the first field.</summary>
    public void StartTyping()
    {
        if (_sellLine.AmountField.IsVisibleInTree())
        {
            _sellLine.AmountField.GrabFocus();
        }
    }

    /// <summary>Takes the keyboard out of the fields, which keeps a change to a running line.</summary>
    public void StopTyping()
    {
        foreach (LineEdit field in new[] { _sellLine.AmountField, _sellLine.PriceField, _buyLine.AmountField, _buyLine.PriceField })
        {
            if (field.HasFocus())
            {
                field.ReleaseFocus();
            }
        }
    }

    /// <summary>Shows <paramref name="good"/>; hides the panel for null. <paramref name="hasKeys"/> tells the player what the keys do now.</summary>
    public void ShowGood(MarketGood? good, bool hasKeys)
    {
        if (good?.Id != _good)
        {
            // Before the Good changes, so that what was typed goes to the Good it was typed for.
            StopTyping();
            ShowSlip(null, default);
        }

        _shown = good;
        UiKit.SetActive(_panel, good != null);
        if (good == null)
        {
            _good = null;
            return;
        }

        UiKit.SetText(_title, $"{good.Name} {CreditsText.Exact(good.Shown.Price)}");
        UiKit.SetText(_range, RangeText(good));
        UiKit.SetActive(_trades, good.IsOwn);
        _sellLine.SetVisible(good.IsOwn);
        _buyLine.SetVisible(good.IsOwn);
        UiKit.SetActive(_sideLines, !good.IsOwn || good.Read.Count > 0);
        _broker.ShowGood(good);
        ShowSends(good);
        UiKit.SetActive(_keys, hasKeys);
        _keys.Source = good.IsOwn ? TraderKeys : SpectatorKeys;
        if (good.IsOwn && good.Sides.Count > 0)
        {
            ShowOwn(good, good.Sides[0]);
        }
        else
        {
            UiKit.SetText(_sideLines, string.Join('\n', good.Sides.Select(side => LinesText(good, side))));
        }

        if (good.IsOwn)
        {
            UiKit.SetText(_sideLines, string.Join('\n', good.Read.Select(rival => LinesText(good, rival))));
        }

        _good = good.Id;
    }

    private void Ask(Func<SideId, DefinitionId, MatchOrder> order)
    {
        if (_good is DefinitionId good)
        {
            OrderAsked?.Invoke(side => order(side, good));
        }
    }

    private void ShowOwn(MarketGood good, SideView own)
    {
        int stock = good.StockOf(own);
        _sellMany.Interactable = stock >= Many;
        _sellFew.Interactable = stock >= Few;
        _buyFew.Interactable = good.CanBuy(own, Few);
        _buyMany.Interactable = good.CanBuy(own, Many);
        UiKit.SetText(_sums, $"{Many} bring {CreditsText.Exact(good.EarnedBy(Many))}, cost {CreditsText.Exact(good.CostOf(Many))}");

        GoodLines? lines = good.LinesOf(own);
        (int, Credits)? sell = lines?.Sell is SellLine selling ? (selling.Keep, selling.Above) : null;
        (int, Credits)? buy = lines?.Buy is BuyLine buying ? (buying.UpTo, buying.Below) : null;
        if (good.Id != _good)
        {
            // Lines to start from that do nothing yet: the price now, and what the Side has.
            var price = Credits.Of((int)good.Shown.Price.Whole);
            _sellLine.Reset(sell, stock, price + Credits.Of(1));
            _buyLine.Reset(buy, stock, price);
            return;
        }

        _sellLine.ShowRunning(sell);
        _buyLine.ShowRunning(buy);
    }

    private static string RangeText(MarketGood good)
    {
        IEnumerable<Credits> prices = good.Shown.History.Append(good.Shown.Price);
        return $"{CreditsText.Exact(prices.Min())} to {CreditsText.Exact(prices.Max())} in the last {good.Economy.PriceSamples * good.Economy.PriceSampleSeconds / 60} minutes";
    }

    private static string LinesText(MarketGood good, SideView side) => $"{SideNames.Of(side.Side)}: {LinesText(good.LinesOf(side))}";

    /// <summary>What a Side's lines do, in words.</summary>
    public static string LinesText(GoodLines? lines)
    {
        List<string> parts = [];
        if (lines?.Sell is SellLine sell)
        {
            parts.Add($"keeps {sell.Keep} and sells the rest above {CreditsText.Typed(sell.Above)}");
        }

        if (lines?.Buy is BuyLine buy)
        {
            parts.Add($"buys up to {buy.UpTo} below {CreditsText.Typed(buy.Below)}");
        }

        return parts.Count > 0 ? string.Join("; ", parts) : "no lines";
    }
}
