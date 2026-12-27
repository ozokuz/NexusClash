using System;
using Godot;
using NexusClash.MapEvents.Stories;
using NexusClash.Peoples;
using NexusClash.Simulation.Definitions;

namespace NexusClash.MapEvents;

/// <summary>Editor-authored Map events of a Match mode: which there are, how often they come and where. <see cref="MapEventsRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class MapEventsDefinition : Resource
{
    [Export] public PlaceSetDefinition[] Grounds { get; set; } = [];

    /// <summary>What a Map keeps free for the first landing of Traders, before the grounds; null in a mode without Traders.</summary>
    [Export] public PlaceSetDefinition? LandingRoom { get; set; }

    /// <summary>Which Ramp begins the match closed, for the event that opens it; null where none does.</summary>
    [Export] public ClosedRampDefinition? ClosedRamp { get; set; }

    /// <summary>When the first Call comes, in seconds.</summary>
    [Export] public int FirstSeconds { get; set; }

    /// <summary>How long from one Call to the next, in seconds.</summary>
    [Export] public int EverySeconds { get; set; }

    /// <summary>The same two when events are rare.</summary>
    [Export] public int RareFirstSeconds { get; set; }

    /// <summary>See <see cref="RareFirstSeconds"/>.</summary>
    [Export] public int RareEverySeconds { get; set; }

    /// <summary>The same two in a restless match.</summary>
    [Export] public int RestlessFirstSeconds { get; set; }

    /// <summary>See <see cref="RestlessFirstSeconds"/>.</summary>
    [Export] public int RestlessEverySeconds { get; set; }

    /// <summary>Where a Weather cycle runs, the number of the one with the first Call instead of all of these, and how many cycles from one to the next.</summary>
    [Export] public int FirstCycle { get; set; }

    /// <summary>See <see cref="FirstCycle"/>.</summary>
    [Export] public int EveryCycles { get; set; } = 1;

    /// <summary>The same two when events are rare.</summary>
    [Export] public int RareFirstCycle { get; set; }

    /// <summary>See <see cref="RareFirstCycle"/>.</summary>
    [Export] public int RareEveryCycles { get; set; } = 1;

    /// <summary>The same two in a restless match.</summary>
    [Export] public int RestlessFirstCycle { get; set; }

    /// <summary>See <see cref="RestlessFirstCycle"/>.</summary>
    [Export] public int RestlessEveryCycles { get; set; } = 1;

    /// <summary>What events need where Goods lie somewhere and people fight; null in a mode with Stockpiles.</summary>
    [Export] public OpenCountryDefinition? Open { get; set; }

    /// <summary>The neutral peoples who live on the Map; null in a mode without any.</summary>
    [Export] public PeoplesDefinition? Peoples { get; set; }

    /// <summary>The most cards in the deck of a match.</summary>
    [Export] public int DeckSize { get; set; }

    /// <summary>How far a Rumour, a Call and a Close stay from other news, in seconds.</summary>
    [Export] public int QuietSeconds { get; set; }

    /// <summary>How long before the Closing Bell the last event is over, in seconds.</summary>
    [Export] public int ClearBeforeBellSeconds { get; set; }

    /// <summary>What prizes are worth when they are small, in thousandths of what they usually are.</summary>
    [Export] public int SmallPrizePerMille { get; set; }

    /// <summary>The same when they are large.</summary>
    [Export] public int LargePrizePerMille { get; set; }

    /// <summary>The chains of events, whose steps are all in the <see cref="Catalogue"/>.</summary>
    [Export] public StoryDefinition[] Stories { get; set; } = [];

    /// <summary>In how many of a thousand matches one of them comes.</summary>
    [Export] public int StoryPerMille { get; set; }

    /// <summary>After how many other events it begins at the latest.</summary>
    [Export] public int LatestStoryStart { get; set; }

    [Export] public MapEventDefinition[] Catalogue { get; set; } = [];

    /// <summary>How long a load that was fetched from an event lies where it was put down, in seconds.</summary>
    [Export] public float PutDownSeconds { get; set; }

    public MapEventsRecord ToRecord() => new()
    {
        Grounds = [.. Array.ConvertAll(Grounds, grounds => grounds.ToRecord())],
        LandingRoom = LandingRoom?.ToRecord(),
        ClosedRamp = ClosedRamp?.ToRecord(),
        Times = new CallTimesRecord(FirstSeconds, EverySeconds, FirstCycle, EveryCycles),
        RareTimes = new CallTimesRecord(RareFirstSeconds, RareEverySeconds, RareFirstCycle, RareEveryCycles),
        RestlessTimes = new CallTimesRecord(RestlessFirstSeconds, RestlessEverySeconds, RestlessFirstCycle, RestlessEveryCycles),
        Open = Open?.ToRecord(),
        Peoples = Peoples?.ToRecord(),
        DeckSize = DeckSize,
        QuietSeconds = QuietSeconds,
        ClearBeforeBellSeconds = ClearBeforeBellSeconds,
        PutDownSeconds = PutDownSeconds,
        SmallPrizePerMille = SmallPrizePerMille,
        LargePrizePerMille = LargePrizePerMille,
        Stories = [.. Array.ConvertAll(Stories, story => story.ToRecord())],
        StoryPerMille = StoryPerMille,
        LatestStoryStart = LatestStoryStart,
        Catalogue = [.. Array.ConvertAll(Catalogue, each => each.ToRecord())],
    };
}
