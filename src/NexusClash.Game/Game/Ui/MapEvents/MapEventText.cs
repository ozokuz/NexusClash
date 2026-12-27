using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.MapEvents;
using NexusClash.MapEvents.Stories;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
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

    /// <summary>What <paramref name="each"/> brings, with a word on it where the Host made prizes <paramref name="prizePerMille"/> thousandths of that.</summary>
    public static string PrizeOf(MapEventDefinition each, int prizePerMille)
    {
        ArgumentNullException.ThrowIfNull(each);
        string prize = each.Fill(each.PrizeText);
        return prizePerMille == 1000 || prize.Length == 0 || !each.ToRecord().HasPrize ? prize
            : $"{prize} (Prizes are {(prizePerMille < 1000 ? "small" : "large")}: {prizePerMille / 10}% of that.)";
    }

    /// <summary>What was done at the steps before <paramref name="mapEvent"/>, and how it stands now; empty for an event without history.</summary>
    public static string History(StoryView? story, DefinitionId mapEvent)
    {
        if (story == null || !story.Steps.Contains(mapEvent) || MatchConfig.FindStory(story.Id) is not StoryDefinition words)
        {
            return string.Empty;
        }

        return string.Join(" ", story.Notes.Where(note => note.Event != mapEvent).Select(words.TextOf).Append(words.StateText(story)).Where(line => line.Length > 0));
    }

    public static string PaceName(EventPace pace) => pace switch
    {
        EventPace.Off => "Off",
        EventPace.Rare => "Rare",
        EventPace.Restless => "Restless",
        _ => "Normal",
    };

    public static string KindName(MapEventKind kind) => kind switch
    {
        MapEventKind.Race => "Races",
        MapEventKind.Goods => "Goods",
        MapEventKind.Force => "Force",
        MapEventKind.Shared => "Shared",
        MapEventKind.World => "World",
        MapEventKind.People => "Peoples",
        _ => "Stories",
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
        if (current.IsOpen && seconds <= 0 && MatchConfig.FindMapEvent(current.Event) is { StaysOpen: true })
        {
            return "stays open";
        }

        return $"{(current.IsOpen ? "closes" : "begins")} in {seconds / 60}:{seconds % 60:00}";
    }

    /// <summary>How an event ended: a line for each Side that took part, best first, with what that brought it.</summary>
    public static string End(MapEventEnd end, MapEventDefinition? each)
    {
        ArgumentNullException.ThrowIfNull(end);
        return end.Sides.Count == 0 ? each?.NobodyCameText ?? "Nobody came." : string.Join("\n", end.Sides.Select(share => EndOf(share, each?.ScoreText ?? string.Empty)));
    }

    private static string EndOf(MapEventShare share, string scoreText)
    {
        List<string> parts = scoreText.Length == 0 ? [] : [$"{share.Score} {(share.Score == 1 ? scoreText.TrimEnd('s') : scoreText)}"];
        if (share.Paid.Hundredths != 0)
        {
            parts.Add(share.Paid.Hundredths > 0 ? $"paid {CreditsText.Whole(share.Paid)} Credits" : $"pays {CreditsText.Whole(new Credits(-share.Paid.Hundredths))} Credits");
        }

        if (share.Goods != 0)
        {
            parts.Add(share.Goods > 0 ? $"gets {share.Goods} Goods" : $"loses {-share.Goods} Goods");
        }

        if (share.Claims != 0)
        {
            parts.Add(share.Claims == 1 ? "gets a Claim" : $"gets {share.Claims} Claims");
        }

        if (share.Renown != 0)
        {
            parts.Add($"{(share.Renown > 0 ? "wins" : "loses")} {Math.Abs(share.Renown)} Renown");
        }

        return parts.Count == 0 ? $"{share.Rank}. {SideNames.Of(share.Side)}" : $"{share.Rank}. {SideNames.Of(share.Side)}: {string.Join(", ", parts)}";
    }

    /// <summary>What each Side has by events so far, the most first; empty where nobody has any.</summary>
    public static string Renown(MapEventsView events)
    {
        ArgumentNullException.ThrowIfNull(events);
        string[] all = [.. (events.Open?.Renown ?? []).Select((renown, side) => (Side: (SideId)side, Renown: renown)).Where(each => each.Renown != 0).OrderByDescending(each => each.Renown).Select(each => $"{SideNames.Of(each.Side)} {each.Renown}")];
        return all.Length == 0 ? string.Empty : $"Renown: {string.Join(", ", all)}.";
    }

    private static string LowerFirst(string text) => text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];
}
