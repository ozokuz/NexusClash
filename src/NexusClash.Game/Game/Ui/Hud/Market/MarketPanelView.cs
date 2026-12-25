using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>
/// The Market on the HUD, authored in market_panel.tscn: the player's Credits, their next Upkeep and a <see cref="MarketRow"/>
/// for each Good on the Market. It shows only in a match that has one; a Spectator sees the prices without the rest.
/// </summary>
public sealed partial class MarketPanelView : Node
{
    [Export] private Control _panel = null!;
    [Export] private Label _credits = null!;
    [Export] private Label _upkeep = null!;
    [Export] private Container _list = null!;
    [Export] private PackedScene _rowScene = null!;

    private readonly List<MarketRow> _rows = [];
    private MatchController? _match;
    private MatchView? _shown;

    public Control Panel => _panel;
    public Label CreditsLabel => _credits;
    public Label UpkeepLabel => _upkeep;

    /// <summary>The rows, in the Market's order of Goods.</summary>
    public IReadOnlyList<MarketRow> Rows => _rows;

    /// <summary>Shows the Market in <paramref name="match"/>'s views from now on.</summary>
    public void Bind(MatchController? match)
    {
        _match = match;
        _shown = null;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (_match != null && GodotObject.IsInstanceValid(_match) && !ReferenceEquals(_match.LastView, _shown))
        {
            Refresh();
        }
    }

    /// <summary>Redraws everything from the newest view now.</summary>
    public void Refresh()
    {
        MatchController? match = _match != null && GodotObject.IsInstanceValid(_match) ? _match : null;
        _shown = match?.LastView;
        if (match?.Definitions is not MatchDefinitions definitions || _shown?.Market is not MarketView market
            || definitions.ModeOrDefault(match.Config.Mode).Economy is not EconomyRecord economy)
        {
            UiKit.SetActive(_panel, false);
            return;
        }

        SideView? own = match.IsSpectating ? null : _shown.SideOf(match.LocalSide);
        SideBooksView? books = own?.Books;
        UiKit.SetActive(_credits, books != null);
        UiKit.SetText(_credits, books == null ? string.Empty : $"{CreditsText.Whole(books.Credits)} Credits");
        UiKit.SetText(_upkeep, UpkeepText(match.Config, books, market.SecondsToSettlement));

        KeepRows(market.Goods.Count);
        for (int i = 0; i < market.Goods.Count; i++)
        {
            MarketGoodView good = market.Goods[i];
            _rows[i].ShowGood(good, definitions.GetGood(good.Good), match.Config.GetGoodDefinition(good.Good), economy, books == null ? null : own!.Goods?[good.Good] ?? 0, own?.Land?.StockpileRoom ?? economy.StockpileRoom, books);
        }

        UiKit.SetActive(_panel, true);
    }

    private static string UpkeepText(MatchConfig config, SideBooksView? books, float seconds)
    {
        string due = books == null ? string.Empty : string.Join(", ", books.Upkeep.Where(amount => amount.Amount > 0).Select(amount => $"{amount.Amount} {config.Goods.GetDisplayName(amount.Good)}"));
        return $"Upkeep{(due.Length > 0 ? $": {due}" : string.Empty)} in {Mathf.CeilToInt(seconds)} s";
    }

    private void KeepRows(int count)
    {
        while (_rows.Count > count)
        {
            MarketRow last = _rows[^1];
            _rows.RemoveAt(_rows.Count - 1);
            Node root = last.GetParent();
            _list.RemoveChild(root);
            root.QueueFree();
        }

        while (_rows.Count < count)
        {
            Node root = _rowScene.Instantiate();
            MarketRow row = root.GetNode<MarketRow>("%MarketRowLogic");
            int index = _rows.Count;
            row.TradeAsked += amount => Trade(index, amount);
            _list.AddChild(root);
            _rows.Add(row);
        }
    }

    private void Trade(int index, int amount)
    {
        if (_match is not MatchController match || LanSession.From(this) is { IsLanMatch: true, IsGameplayReady: false }
            || _shown?.Market is not MarketView market || index >= market.Goods.Count)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        DefinitionId good = market.Goods[index].Good;
        MatchOrder order = amount > 0 ? MatchOrder.BuyGood(match.LocalSide, good, amount) : MatchOrder.SellGood(match.LocalSide, good, -amount);
        match.Submit(order, outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
    }
}
