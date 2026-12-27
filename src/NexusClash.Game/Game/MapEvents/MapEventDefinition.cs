using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Cards;
using NexusClash.Data;
using NexusClash.MapEvents.Contests;
using NexusClash.MapEvents.Effects;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Weather;

namespace NexusClash.MapEvents;

/// <summary>Editor-authored Map event: what players read and see of it, and the parts it is made of. <see cref="MapEventRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class MapEventDefinition : Resource
{
    /// <summary>The event's stable id in lowercase snake_case.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;
    [Export] public Texture2D? Icon { get; set; }

    /// <summary>The one line everybody reads at the Rumour.</summary>
    [Export] public string RumourText { get; set; } = string.Empty;

    /// <summary>What to do, on its card. Its numbers go in as <see cref="DataText"/> says, as in the two below.</summary>
    [Export] public string TaskText { get; set; } = string.Empty;

    /// <summary>What that brings.</summary>
    [Export] public string PrizeText { get; set; } = string.Empty;

    /// <summary>What the Map has to have for it, for the list of the deck; empty for nothing.</summary>
    [Export] public string NeedsText { get; set; } = string.Empty;

    /// <summary>What happens when nobody does it.</summary>
    [Export] public string NobodyText { get; set; } = string.Empty;

    /// <summary>What a Side's score counts, as in "12 crates"; empty when the score says nothing.</summary>
    [Export] public string ScoreText { get; set; } = string.Empty;

    /// <summary>What is said at the Close when nobody took part.</summary>
    [Export] public string NobodyCameText { get; set; } = "Nobody came.";

    /// <summary>What stands on its ground from the Call to the Close, a <see cref="World.MapEvents.MapEventProp"/>; null for nothing.</summary>
    [Export] public PackedScene? Prop { get; set; }

    [Export] public MapEventKind Kind { get; set; }

    /// <summary>How long before the Call the Rumour goes round, in seconds.</summary>
    [Export] public int RumourSeconds { get; set; }

    /// <summary>How long after the Call it closes at the latest, in seconds.</summary>
    [Export] public int StaySeconds { get; set; }

    /// <summary>In which phase of the Weather its Call comes, where a cycle runs.</summary>
    [Export] public WeatherPhase Opens { get; set; }

    /// <summary>What ends it there before its time is up.</summary>
    [Export] public EventEnding Ends { get; set; }

    /// <summary>How many times it comes again after a Close with nobody there.</summary>
    [Export] public int Returns { get; set; }

    /// <summary>For whom its places are fair: the first of these the Map has. Empty for an event without a place.</summary>
    [Export] public Godot.Collections.Array<PlaceSharing> Places { get; set; } = [];

    /// <summary>How many places it goes through at most, one after the other; 0 for an event that stays where it is.</summary>
    [Export] public int MostPlaces { get; set; }

    /// <summary>With how few places such an event can still be held.</summary>
    [Export] public int LeastPlaces { get; set; }

    /// <summary>What the Map keeps its own place free for; empty for an event that is held at any of the common ones.</summary>
    [Export] public string Use { get; set; } = string.Empty;

    /// <summary>True when one can go on with it after the Close, as long as it isn't done.</summary>
    [Export] public bool StaysOpen { get; set; }

    [Export] public ContestDefinition? Contest { get; set; }
    [Export] public EventEffectDefinition[] Rewards { get; set; } = [];
    [Export] public EventEffectDefinition[] Unanswered { get; set; } = [];

    /// <summary>The ids of the Environments it happens in; empty for all.</summary>
    [Export] public string[] Environments { get; set; } = [];

    /// <summary>The Formats it happens in; empty for all.</summary>
    [Export] public Godot.Collections.Array<MatchFormat> Formats { get; set; } = [];

    /// <summary>What winning it is worth, in Credits and roughly: for Bots.</summary>
    [Export] public int RoughWorth { get; set; }

    /// <summary>How many Workers an answer takes, roughly: for Bots.</summary>
    [Export] public int RoughWorkers { get; set; }

    /// <summary>What an answer costs besides, in Credits and roughly: for Bots.</summary>
    [Export] public int RoughCost { get; set; }

    /// <summary>True when the order of its places matters, so that they are numbered.</summary>
    public bool IsRoute => MostPlaces > 0;

    /// <summary>The cards that its contest and its effects play.</summary>
    public IEnumerable<CardDefinition> Cards => (Contest?.Cards ?? []).Concat(Rewards.Concat(Unanswered).SelectMany(effect => effect.Cards));

    /// <summary><paramref name="text"/>, one of its texts, with its numbers.</summary>
    public string Fill(string text) => DataText.Fill(text, this);

    /// <summary>The same in a match whose prizes are worth <paramref name="prizePerMille"/> thousandths of the authored ones.</summary>
    public string FillAsPlayed(string text, int prizePerMille) => DataText.Fill(text, this, prizePerMille: prizePerMille);

    public MapEventRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Kind = Kind,
        RumourSeconds = RumourSeconds,
        StaySeconds = StaySeconds,
        Opens = Opens,
        Ends = Ends,
        Returns = Returns,
        Places = [.. Places],
        MostPlaces = MostPlaces,
        LeastPlaces = LeastPlaces,
        Use = Use.Length == 0 ? null : new DefinitionId(Use),
        StaysOpen = StaysOpen,
        Contest = Contest?.ToRecord() ?? throw new InvalidOperationException($"Map event \"{Id}\" has no Contest."),
        Rewards = [.. Array.ConvertAll(Rewards, effect => effect.ToRecord())],
        Unanswered = [.. Array.ConvertAll(Unanswered, effect => effect.ToRecord())],
        Environments = AuthoredIds.ToIds(Environments),
        Formats = [.. Formats],
        RoughWorth = RoughWorth,
        RoughWorkers = RoughWorkers,
        RoughCost = RoughCost,
    };
}
