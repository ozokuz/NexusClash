using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>The Side's Credits and next Upkeep on the Stockpile bar, in a match with a Market.</summary>
public sealed partial class StockpileBarView
{
    [Export] private PanelContainer _booksEntry = null!;
    [Export] private Label _credits = null!;
    [Export] private Label _upkeep = null!;

    public string CreditsText => _credits.Text;
    public string UpkeepText => _upkeep.Text;

    private void RefreshBooks()
    {
        MatchView? view = _match != null && GodotObject.IsInstanceValid(_match) ? _match.LastView : null;
        SideView? side = _side != null ? view?.SideOf(_side.Side) : null;
        if (view?.Market is not MarketView market || side?.Books is not SideBooksView books)
        {
            UiKit.SetActive(_booksEntry, false);
            return;
        }

        UiKit.SetActive(_booksEntry, true);
        UiKit.SetText(_credits, $"{Market.CreditsText.Whole(books.Credits)} Credits");
        string due = string.Join(", ", books.Upkeep.Where(amount => amount.Amount > 0).Select(amount => $"{amount.Amount} {_match!.Config.Goods.GetDisplayName(amount.Good)}"));
        int seconds = Mathf.CeilToInt(market.SecondsToSettlement);
        UiKit.SetText(_upkeep, due.Length > 0 ? $"-{due} in {seconds / 60}:{seconds % 60:00}" : string.Empty);
        bool isShort = books.Upkeep.Any(amount => amount.Amount > (side.Goods?[amount.Good] ?? 0));
        string variation = (isShort ? UiTextStyle.SmallBoldAmber : UiTextStyle.SmallMuted).Variation;
        if (_upkeep.ThemeTypeVariation != variation)
        {
            _upkeep.ThemeTypeVariation = variation;
        }
    }

    private static TooltipContent BooksTooltip() => new()
    {
        Title = "Credits and Upkeep",
        Body = "Credits buy Goods at the Exchange. Upkeep takes Goods from the Stockpile when the time is up, and buys what is missing with Credits.",
    };
}
