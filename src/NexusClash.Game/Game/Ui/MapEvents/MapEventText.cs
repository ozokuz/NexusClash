using System;
using System.Linq;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.Ui.MapEvents;

/// <summary>The words about Map events that Match setup, the card and the deck share.</summary>
public static class MapEventText
{
    /// <summary>The third line of a card.</summary>
    public static string IfNobody(MapEventDefinition each)
    {
        ArgumentNullException.ThrowIfNull(each);
        return $"If nobody comes: {LowerFirst(each.Fill(each.NobodyText))}";
    }

    public static string PaceName(EventPace pace) => pace switch
    {
        EventPace.Off => "Off",
        EventPace.Rare => "Rare",
        EventPace.Restless => "Restless",
        _ => "Normal",
    };

    public static string PrizesName(EventPrizes prizes) => prizes switch
    {
        EventPrizes.Small => "Small",
        EventPrizes.Large => "Large",
        _ => "Normal",
    };

    /// <summary>What a list of the deck says above its <paramref name="cards"/> when a match draws from at most <paramref name="deckSize"/> of them.</summary>
    public static string DeckNote(int cards, int deckSize) => cards switch
    {
        0 => "No Map event fits this match.",
        1 => "The deck holds one card. It is played once at most.",
        _ when cards > deckSize => $"The deck holds {deckSize} of these {cards} cards. Nobody knows which, or their order.",
        _ => $"The deck holds these {cards} cards, each once. Nobody knows their order.",
    };

    /// <summary>When it begins, or how long it is still open.</summary>
    public static string Clock(MapEventView current)
    {
        ArgumentNullException.ThrowIfNull(current);
        int seconds = (int)MathF.Ceiling(current.SecondsLeft);
        return $"{(current.IsOpen ? "closes" : "begins")} in {seconds / 60}:{seconds % 60:00}";
    }

    /// <summary>How an event ended: a line for each Side that took part, best first.</summary>
    public static string End(MapEventEnd end)
    {
        ArgumentNullException.ThrowIfNull(end);
        return end.Sides.Count == 0 ? "Nobody came."
            : string.Join("\n", end.Sides.Select(share => $"{share.Rank}. {SideNames.Of(share.Side)}: {share.Score}{(share.Paid.Hundredths > 0 ? $", paid {CreditsText.Whole(share.Paid)} Credits" : string.Empty)}"));
    }

    private static string LowerFirst(string text) => text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];
}
