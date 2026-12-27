using System;
using System.Linq;
using NexusClash.Match;
using NexusClash.Peoples;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.Peoples;

/// <summary>What the HUD says about neutral peoples. What one of them alone would say is in its <see cref="NeutralPeopleDefinition"/>.</summary>
public static class PeopleText
{
    /// <summary>What they think of a Side, in a few words.</summary>
    public static string Feeling(LikingView liking, int flagLiking)
    {
        ArgumentNullException.ThrowIfNull(liking);
        return liking.GrudgeCycles > 0 ? $"A grudge for {Cycles(liking.GrudgeCycles)}"
            : liking.Liking >= flagLiking ? "Friends"
            : liking.Liking > 0 ? "They like it"
            : "They hardly know it";
    }

    /// <summary>Why they like <paramref name="side"/> more or less since <paramref name="note"/>.</summary>
    /// <param name="isOwn">True for the player's own Side, to which they give their own words.</param>
    public static string Why(PeopleNote note, NeutralPeopleDefinition? words, bool isOwn)
    {
        string text = note.Reason switch
        {
            LikingReason.WishesMet => "everything they wanted was there",
            LikingReason.WishesUnmet => "they waited for nothing",
            LikingReason.Insult => InsultOf(note, words, isOwn),
            LikingReason.AttackedThem => "it attacked them",
            LikingReason.AttackedOthers => "it attacked another people, and they heard of it",
            LikingReason.CrossedBorder => "its fighters were the first across a border",
            LikingReason.TookStore => "it took the store of the King of Here, and they heard of it",
            LikingReason.WasGentle => "it was gentle in a Glade next to them",
            LikingReason.WasRude => "it was rude in a Glade next to them",
            LikingReason.Forgave => "they got over it",
            _ => string.Empty,
        };
        return $"Cycle {note.Cycle}: {text}";
    }

    /// <summary>All that is remembered of a Side, the newest first.</summary>
    public static string History(LikingView liking, NeutralPeopleDefinition? words, bool isOwn)
    {
        ArgumentNullException.ThrowIfNull(liking);
        return liking.Notes.Count == 0 ? "Nothing happened between them so far." : string.Join("\n", liking.Notes.Reverse().Select(note => $"{Why(note, words, isOwn)} (liking {note.Liking})"));
    }

    /// <summary>What everybody, or only <paramref name="viewer"/>, hears; empty for what isn't told to it.</summary>
    /// <param name="viewer">The player's Side; null for a Spectator.</param>
    public static string News(PeopleTurned news, SideId? viewer)
    {
        ArgumentNullException.ThrowIfNull(news);
        string people = MatchConfig.GetPeopleDisplayName(news.People);
        bool isOwn = news.Side == viewer;
        string side = SideNames.Of(news.Side);
        return news.News switch
        {
            PeopleNews.FlagRaised => isOwn ? $"{people}: your flag flies there now" : $"{people}: {side}'s flag flies there now",
            PeopleNews.FlagLowered => isOwn ? $"{people}: your flag came down" : $"{people}: {side}'s flag came down",
            PeopleNews.Grudge => isOwn ? $"{people} bear you a grudge" : string.Empty,
            PeopleNews.Attacked => isOwn ? $"You attacked {people}. All peoples heard of it" : $"{side} attacked {people}",
            PeopleNews.RiverBack => "The river is back",
            PeopleNews.Accused => $"{people}: somebody complained of you",
            PeopleNews.CaseWon => $"{people}: you were right. You will be paid",
            PeopleNews.CaseLost => $"{people}: you were guilty. You pay",
            PeopleNews.Settled => $"{people}: the other side paid you",
            PeopleNews.Withdrawn => $"{people}: the complaint of you was withdrawn",
            PeopleNews.Disturbed => isOwn ? $"{people} saw you attack near them" : string.Empty,
            PeopleNews.StoodUp => $"{people} stood up for {(isOwn ? "you" : side)}. They sit down there soon",
            PeopleNews.MovedIn => isOwn ? $"{people} moved into your town" : $"{people} moved into {side}'s town",
            PeopleNews.MovedOut => isOwn ? $"{people} left your town" : $"{people} left {side}'s town",
            PeopleNews.EnvoyCame => isOwn ? $"Your envoy is at {people}" : $"{side} has an envoy at {people}",
            PeopleNews.EnvoyOutdone => isOwn ? $"{people} got a richer gift. Your envoy goes home" : string.Empty,
            PeopleNews.EnvoyThrownOut => isOwn ? $"{people} threw your envoy out" : $"{people} threw {side}'s envoy out",
            PeopleNews.EnvoyRefused => $"{people} have an envoy who brought as much. Yours goes home",
            PeopleNews.EnvoyRecalled => isOwn ? $"Your envoy at {people} goes home" : string.Empty,
            PeopleNews.GateShut => isOwn ? $"{people} shut their gate to you" : $"{people} shut their gate to {side}",
            _ => string.Empty,
        };
    }

    /// <summary>What everybody hears of a Side that is about to win by Renown, or no longer.</summary>
    /// <param name="viewer">The player's Side; null for a Spectator.</param>
    public static string Renown(RenownStretch stretch, SideId? viewer)
    {
        ArgumentNullException.ThrowIfNull(stretch);
        string who = stretch.Side == viewer ? "You" : SideNames.Of(stretch.Side);
        return stretch.Cycles > 0
            ? $"{who} {(stretch.Side == viewer ? "win" : "wins")} by Renown {WinsAt(stretch.Cycles)}, unless {(stretch.Side == viewer ? "you lose" : "it loses")} the lead"
            : $"{who} lost the lead in Renown";
    }

    /// <summary>When a Side with the lead in Renown wins.</summary>
    public static string WinsAt(int cycles) => cycles == 1 ? "at the end of this Weather cycle" : cycles == 2 ? "at the end of the next Weather cycle" : $"in {cycles} Weather cycles";

    public static string Favour(FavourView favour)
    {
        ArgumentNullException.ThrowIfNull(favour);
        string side = SideNames.Of(favour.For);
        return favour.Kind switch
        {
            FavourKind.Shelter => $"{side}'s Units are dry here in the Storm",
            FavourKind.Guide => $"{side} sees who comes and goes at every settlement",
            FavourKind.Gate when favour.Against is SideId shut => $"The gate is shut to {SideNames.Of(shut)}",
            _ => string.Empty,
        };
    }

    /// <summary>What a Side did, as in "It took 6 Planks from you".</summary>
    public static string Offence(Offence offence, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return offence.Kind switch
        {
            OffenceKind.Robbed => $"took {offence.Amount} {config.Goods.GetDisplayName(offence.Good)}",
            OffenceKind.BrokePromise => "broke a promise",
            OffenceKind.JammedMachine => "jammed the machine",
            OffenceKind.AttackedPeople => "attacked a people",
            _ => string.Empty,
        };
    }

    public static string Cycles(int count) => count == 1 ? "1 cycle" : $"{count} cycles";

    public static string Clock(float seconds)
    {
        int whole = (int)MathF.Ceiling(seconds);
        return $"{whole / 60}:{whole % 60:00}";
    }

    private static string InsultOf(PeopleNote note, NeutralPeopleDefinition? words, bool isOwn) =>
        isOwn && words != null && note.Wish >= 0 && note.Wish < words.Wishes.Length && words.Wishes[note.Wish].GrudgeText is { Length: > 0 } text
            ? words.Fill(text)
            : "it did what they can't stand";
}
