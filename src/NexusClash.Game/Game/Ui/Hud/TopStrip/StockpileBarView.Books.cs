using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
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

    /// <summary>How the Credits look out of Debt, as authored.</summary>
    private string? _creditsStyle;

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
        ShowCredits(books);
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

    /// <summary>"500 Credits", or "Debt 120 of 300" in the colour of how near the limit is.</summary>
    private void ShowCredits(SideBooksView books)
    {
        bool inDebt = books.Credits < default(Credits);
        Credits debt = default(Credits) - books.Credits;
        UiKit.SetText(_credits, inDebt ? $"Debt {Market.CreditsText.Whole(debt)} of {Market.CreditsText.Whole(books.DebtLimit)}" : $"{Market.CreditsText.Whole(books.Credits)} Credits");
        _creditsStyle ??= _credits.ThemeTypeVariation;
        string variation = books.IsAtDebtLimit ? UiTextStyle.SmallBoldBad.Variation : inDebt ? UiTextStyle.SmallBoldAmber.Variation : _creditsStyle;
        if (_credits.ThemeTypeVariation != variation)
        {
            _credits.ThemeTypeVariation = variation;
        }
    }

    private TooltipContent BooksTooltip() => new()
    {
        Title = "Credits and Upkeep",
        Body = "Credits buy Goods at the Exchange. Upkeep takes Goods from the Stockpile when the time is up, and buys what is missing with Credits." + DebtText(),
    };

    private string DebtText()
    {
        if (_match is not { Definitions: { } definitions } || definitions.ModeOrDefault(_match.Config.Mode).Economy?.Debt is not DebtRecord debt)
        {
            return string.Empty;
        }

        return $" You can keep buying without Credits, up to a limit set by what you own. Debt costs {debt.InterestPerMille / 10f:0.#}% each time Upkeep is due."
            + $" At the limit you can buy nothing by hand, and 1 of every {debt.SaleOneIn} Goods that come in is sold.";
    }
}
