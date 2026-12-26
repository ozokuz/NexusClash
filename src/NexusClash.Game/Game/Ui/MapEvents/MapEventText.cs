using System;
using NexusClash.MapEvents;
using NexusClash.Simulation.Definitions;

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

    private static string LowerFirst(string text) => text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];
}
