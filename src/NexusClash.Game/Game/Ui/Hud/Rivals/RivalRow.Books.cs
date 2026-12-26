using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Rivals;

/// <summary>What a Side's row says of its good name and its books: that its Shares cost another price than its Worth makes them, with what the player can do about that in their own row, and what the player reads of a rival's.</summary>
public sealed partial class RivalRow
{
    /// <summary>What a price is in thousandths of itself while nothing moves it.</summary>
    public const int UsualPerMille = 1000;

    [Export] private Control _rumour = null!;
    [Export] private Label _rumourText = null!;
    [Export] private UiButton _openBooks = null!;
    [Export] private Control _booksSpace = null!;
    [Export] private Label _books = null!;

    /// <summary>The player wants everybody to read their Stockpile.</summary>
    public event Action? OpenBooksAsked;

    public string RumourText => _rumour.Visible ? _rumourText.Text : string.Empty;
    public UiButton OpenBooksButton => _openBooks;

    /// <summary>What the player reads of this rival; empty for nothing.</summary>
    public string BooksText => _booksSpace.Visible ? _books.Text : string.Empty;

    /// <summary>Shows what a player knows of <paramref name="side"/>. A Spectator reads everything elsewhere.</summary>
    public void ShowBooks(SideView side, MatchController match, bool isOwn)
    {
        int perMille = side.Shares?.PricePerMille ?? UsualPerMille;
        UiKit.SetActive(_rumour, perMille != UsualPerMille);
        if (perMille != UsualPerMille)
        {
            UiKit.SetText(_rumourText, $"Shares cost {Math.Abs(perMille - UsualPerMille) / 10f:0.#}% {(perMille < UsualPerMille ? "less" : "more")}");
            UiKit.SetActive(_openBooks, isOwn && perMille < UsualPerMille && !match.HasMatchEnded);
        }

        string known = match.IsSpectating || match.Controls(side.Side) ? string.Empty : KnownText(side, match);
        UiKit.SetText(_books, known);
        UiKit.SetActive(_booksSpace, known.Length > 0);
    }

    private static string KnownText(SideView side, MatchController match)
    {
        List<string> lines = [];
        if (side.Books is { } books)
        {
            lines.Add($"Has {CreditsText.Whole(books.Credits)} Credits");
        }

        if (side.Goods is GoodAmounts goods)
        {
            lines.Add($"Stockpile: {(goods.IsEmpty ? "nothing" : string.Join(", ", goods.Select(each => $"{each.Amount} {match.Config.Goods.GetDisplayName(each.Good)}")))}");
        }

        // The Market panel has the lines a Broker's Office reads.
        if (side.Books != null)
        {
            lines.AddRange((side.MarketLines ?? []).Select(line => $"{match.Config.Goods.GetDisplayName(line.Good)}: {MarketGoodPanel.LinesText(line)}"));
            if (side.Pocket is { Held.Count: > 0 } pocket)
            {
                lines.Add($"Holds {string.Join(" and ", pocket.Held.Select(MatchConfig.GetCardDisplayName))}");
            }
        }

        return string.Join('\n', lines);
    }

    private void ReadyBooks()
    {
        _openBooks.Pressed += () => OpenBooksAsked?.Invoke();
        UiKit.AddTooltip(_openBooks, static () => new TooltipContent
        {
            Title = "Open your books",
            Body = "Everybody reads your Stockpile for a while, and stops believing the papers at once. You could also use the time to buy your own Shares.",
        });
    }
}
