using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Definitions;

/// <summary>What sort of thing a Map event asks for: what the Rumour tells, and what a Host may leave out. Resources hold the numbers: append only.</summary>
public enum MapEventKind
{
    Race = 0,
    Goods = 1,
    Force = 2,
    Shared = 3,
    World = 4,
    People = 5,
    Chain = 6,
}

/// <summary>When the Calls of a match come, in seconds of match time: the first, and how long from one to the next. One that would come too close to something else comes later.</summary>
/// <param name="FirstCycle">Where a Weather cycle runs, the number of the one with the first Call instead; 0 to go by the seconds there too.</param>
/// <param name="EveryCycles">How many cycles from one to the next there.</param>
public sealed record CallTimesRecord(int FirstSeconds, int EverySeconds, int FirstCycle = 0, int EveryCycles = 1);

/// <summary>What ends a Map event besides its own time, where a Weather cycle runs. Resources hold the numbers: append only.</summary>
public enum EventEnding
{
    /// <summary>Nothing: it goes on through a Storm.</summary>
    InTime = 0,

    /// <summary>The Omen begins.</summary>
    WithCalm = 1,

    /// <summary>The Storm breaks.</summary>
    WithOmen = 2,

    /// <summary>The Storm is over.</summary>
    WithStorm = 3,
}

/// <summary>
/// The Map events of a Match mode: its deck, how often a card is drawn, and the places the Map keeps free for them. A mode without it has no events, and holds and walks nothing of them.
/// </summary>
public sealed record MapEventsRecord
{
    /// <summary>The places a Map keeps free for events (<see cref="MapGenerationRules.Reserved"/>).</summary>
    public ValueList<PlaceSetRules> Grounds { get; init; } = [];

    /// <summary>The place a Map keeps free for the first landing of Traders, before the <see cref="Grounds"/>, so that these don't take the last ground that is fair for everyone; null where none come.</summary>
    public PlaceSetRules? LandingRoom { get; init; }

    /// <summary>The Ramp that begins the match closed, for an event that opens it; null where none does.</summary>
    public ClosedRampRules? ClosedRamp { get; init; }

    /// <summary>When Calls come usually, and in a match as it is played.</summary>
    public required CallTimesRecord Times { get; init; }

    /// <summary><see cref="Times"/> of a match with fewer events.</summary>
    public required CallTimesRecord RareTimes { get; init; }

    /// <summary><see cref="Times"/> of a match with more.</summary>
    public required CallTimesRecord RestlessTimes { get; init; }

    /// <summary>The most cards in the deck of a match.</summary>
    public int DeckSize { get; init; }

    /// <summary>How long a Rumour, a Call and a Close each keep from anything else that everybody is told or that happens to everybody, in seconds.</summary>
    public int QuietSeconds { get; init; }

    /// <summary>How long before the Closing Bell the last event is over at the latest, in seconds.</summary>
    public int ClearBeforeBellSeconds { get; init; }

    /// <summary>How long a load that was fetched from an event lies where it was put down, in seconds.</summary>
    public float PutDownSeconds { get; init; }

    /// <summary>What prizes are worth when the Host made them small, in thousandths of what they usually are.</summary>
    public int SmallPrizePerMille { get; init; }

    /// <summary>The same with large ones.</summary>
    public int LargePrizePerMille { get; init; }

    /// <summary>What <paramref name="prizes"/> are worth, in thousandths of what they usually are.</summary>
    public int PerMilleOf(EventPrizes prizes) => prizes switch
    {
        EventPrizes.Small => SmallPrizePerMille,
        EventPrizes.Large => LargePrizePerMille,
        _ => 1000,
    };

    /// <summary>True when nobody hears of an event before its Call. A Host says so.</summary>
    public bool IsCallOnly { get; init; }

    /// <summary>What events need where Goods lie somewhere and people fight; null in a mode with Stockpiles, which holds and walks none of it.</summary>
    public OpenCountryRecord? Open { get; init; }

    /// <summary>The neutral peoples, which are the way to Renown beside events; null where there are none, or where a Host left them out.</summary>
    public PeoplesRecord? Peoples { get; init; }

    /// <summary>The chains of events: a match has one of them at most.</summary>
    public ValueList<StoryRules> Stories { get; init; } = [];

    /// <summary>In how many of a thousand matches one of them comes.</summary>
    public int StoryPerMille { get; init; }

    /// <summary>After how many other events a story begins at the latest. It is never the very first.</summary>
    public int LatestStoryStart { get; init; }

    /// <summary>Every event there is in this mode, whatever world or Format it needs.</summary>
    public ValueList<MapEventRecord> Catalogue { get; init; } = [];

    /// <summary>The cards of a match from the top, as <paramref name="eventSeed"/> shuffles them. It would tell a player what comes: only for the Host, tools and tests.</summary>
    /// <param name="hasTimeForStory">False in a match that is over before a chain of events could be.</param>
    public ValueList<MapEventRecord> Shuffled(DefinitionId environment, MatchFormat format, int eventSeed, bool hasTimeForStory = true)
    {
        HashSet<DefinitionId> steps = [.. Stories.SelectMany(story => story.Later.Append(story.First))];
        MapEventRecord[] deck = [.. Catalogue.Where(each => each.Fits(environment, format) && !steps.Contains(each.Id))];
        var random = MatchRandom.ForMapEvent(eventSeed, 0);
        random.Shuffle(deck);
        StoryRules[] stories = [.. StoriesFor(environment, format)];
        if (!hasTimeForStory || stories.Length == 0 || random.Next(0, 1000) >= StoryPerMille)
        {
            return [.. deck.Take(DeckSize)];
        }

        // It begins early, so that there is time for all of it, but never as the very first thing.
        StoryRules chosen = random.Pick(stories);
        List<MapEventRecord> cards = [.. deck.Take(DeckSize - 1)];
        cards.Insert(SimMath.Min(random.Next(1, LatestStoryStart + 1), cards.Count), Get(chosen.First));
        return [.. cards];
    }

    /// <summary>The chains all of whose events there can be on <paramref name="environment"/> in <paramref name="format"/>.</summary>
    public IEnumerable<StoryRules> StoriesFor(DefinitionId environment, MatchFormat format) =>
        Stories.Where(story => story.Later.Append(story.First).All(step => Catalogue.Any(each => each.Id == step && each.Fits(environment, format))));

    /// <summary>The same without the events that make no sense in <paramref name="economy"/>.</summary>
    internal MapEventsRecord For(EconomyRecord economy) =>
        this with { Catalogue = [.. Catalogue.Where(each => each.Contest.Suits(economy) && each.Rewards.Concat(each.Unanswered).All(effect => effect.Suits(economy)))] };

    /// <summary>
    /// The same without the events whose kind <paramref name="isLeftOut"/> names. A chain goes by the kind of its first event and stays or goes as a whole. No place is kept for an event that can't come, so what stands
    /// there isn't mistaken for a common ground, and no Ramp is closed that nobody could open.
    /// </summary>
    public MapEventsRecord Without(Func<MapEventKind, bool> isLeftOut)
    {
        ArgumentNullException.ThrowIfNull(isLeftOut);
        StoryRules[] stories = [.. Stories.Where(story => !isLeftOut(Get(story.First).Kind))];
        HashSet<DefinitionId> told = [.. stories.SelectMany(story => story.Later.Append(story.First))];
        HashSet<DefinitionId> untold = [.. Stories.Except(stories).SelectMany(story => story.Later.Append(story.First))];
        MapEventRecord[] kept = [.. Catalogue.Where(each => told.Contains(each.Id) || (!untold.Contains(each.Id) && !isLeftOut(each.Kind)))];
        DefinitionId[] unused = [.. Catalogue.Except(kept).Select(each => each.Use).OfType<DefinitionId>().Where(use => !kept.Any(each => each.Use == use))];
        return this with
        {
            Catalogue = [.. kept],
            Stories = [.. stories],
            Grounds = [.. Grounds.Where(ground => !unused.Contains(ground.Use))],
            ClosedRamp = ClosedRamp is ClosedRampRules ramp && unused.Contains(ramp.Use) ? null : ClosedRamp,
        };
    }

    /// <summary>The event <paramref name="id"/>. Throws when the mode has none.</summary>
    public MapEventRecord Get(DefinitionId id) => Catalogue.FirstOrDefault(each => each.Id == id) ?? throw new ArgumentException($"The mode has no Map event \"{id}\".", nameof(id));

    /// <summary>The card <paramref name="id"/> that one of its events can play; null when none does.</summary>
    public CardRecord? FindCard(DefinitionId id) => Catalogue.SelectMany(each => each.Cards).FirstOrDefault(card => card.Id == id);
}

/// <summary>
/// A Map event: when it is told of, where it is, what one does there, what that brings and what happens when nobody comes. It is put together from parts, so a new one is data wherever its parts exist; nothing
/// compares its <see cref="Id"/>.
/// </summary>
public sealed record MapEventRecord
{
    public required DefinitionId Id { get; init; }

    public MapEventKind Kind { get; init; }

    /// <summary>How long before its Call the Rumour goes round, in seconds.</summary>
    public int RumourSeconds { get; init; }

    /// <summary>How long after its Call it closes at the latest, in seconds.</summary>
    public int StaySeconds { get; init; }

    /// <summary>In which phase of the Weather its Call comes, where a cycle runs.</summary>
    public WeatherPhase Opens { get; init; }

    /// <summary>What ends it there before its time is up.</summary>
    public EventEnding Ends { get; init; }

    /// <summary>How many times it comes again after a Close with nobody there. It may be worth more each time.</summary>
    public int Returns { get; init; }

    /// <summary>For whom its places are fair: the first of these a Map has is used. None for an event that is nowhere in particular.</summary>
    public ValueList<PlaceSharing> Places { get; init; } = [];

    /// <summary>What the Map must keep its place free for (<see cref="PlaceSetRules.Use"/>, <see cref="ClosedRampRules.Use"/>), for an event that needs a place of its own; null for one that is held on any of the common ones.</summary>
    public DefinitionId? Use { get; init; }

    /// <summary>True when a contest that isn't decided at the Close goes on for the rest of the match, beside the events that follow.</summary>
    public bool StaysOpen { get; init; }

    /// <summary>
    /// For an event that goes from place to place: how many it has at most. It then takes whole sets of any kind in <see cref="Places"/>, in the order of a way from one to the next that ends at a place for everyone.
    /// 0 for one that uses a single set.
    /// </summary>
    public int MostPlaces { get; init; }

    /// <summary>With how many places such an event can still be held.</summary>
    public int LeastPlaces { get; init; }

    /// <summary>What one does there, and who comes first.</summary>
    public required ContestRules Contest { get; init; }

    /// <summary>What happens when it closes and somebody took part.</summary>
    public ValueList<EventEffect> Rewards { get; init; } = [];

    /// <summary>What happens when it closes and nobody did.</summary>
    public ValueList<EventEffect> Unanswered { get; init; } = [];

    /// <summary>The worlds it happens in; empty for all.</summary>
    public ValueList<DefinitionId> Environments { get; init; } = [];

    /// <summary>The Formats it happens in; empty for all.</summary>
    public ValueList<MatchFormat> Formats { get; init; } = [];

    /// <summary>What winning it is worth, in Credits and very roughly: for Bots.</summary>
    public int RoughWorth { get; init; }

    /// <summary>How many Workers an answer takes, roughly: for Bots.</summary>
    public int RoughWorkers { get; init; }

    /// <summary>What an answer costs besides, in Credits and very roughly: for Bots.</summary>
    public int RoughCost { get; init; }

    /// <summary>Every card it can play.</summary>
    internal IEnumerable<CardRecord> Cards => Contest.Cards.Concat(Rewards.Concat(Unanswered).SelectMany(effect => effect.Cards));

    /// <summary>True when it can happen in <paramref name="environment"/> and <paramref name="format"/>.</summary>
    public bool Fits(DefinitionId environment, MatchFormat format) => (Environments.Count == 0 || Environments.Contains(environment)) && (Formats.Count == 0 || Formats.Contains(format));

    /// <summary>The same with what one gets by it at <paramref name="perMille"/> thousandths.</summary>
    internal MapEventRecord WithPrize(int perMille) => this with
    {
        Contest = Contest.WithPrize(perMille),
        Rewards = [.. Rewards.Select(reward => reward.WithPrize(perMille))],
        Unanswered = [.. Unanswered.Select(effect => effect.WithPrize(perMille))],
    };

    /// <summary>True when small or large prizes change anything about it.</summary>
    public bool HasPrize => WithPrize(2000) != this || WithPrize(500) != this;
}
