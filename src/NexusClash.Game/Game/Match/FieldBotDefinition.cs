using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored numbers by which Bots go about Glades, Map events and neutral peoples in a mode without a Market, and their levels. <see cref="FieldBotRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class FieldBotDefinition : Resource
{
    /// <summary>How long it is from one look round to the next, in seconds.</summary>
    [Export] public float LookSeconds { get; set; } = 1f;

    /// <summary>What they reckon things are worth that have no price.</summary>
    [Export] public WorthGuessDefinition? Guesses { get; set; }

    /// <summary>What a Worker brings at home in a minute, in Credits.</summary>
    [Export] public int HandCredits { get; set; }

    /// <summary>How many Workers stay at home whatever there is to win.</summary>
    [Export] public int HomeHands { get; set; }

    /// <summary>The most of its Workers a Side sends out, in thousandths.</summary>
    [Export] public int AwayPerMille { get; set; }

    /// <summary>How far a Glade can be from the HQ for a crew to go there, in metres on foot.</summary>
    [Export] public int ReachMeters { get; set; }

    /// <summary>From when on they look for Glades at all, in seconds of match time: a town comes first.</summary>
    [Export] public int FirstSeconds { get; set; }

    /// <summary>How long a crew has at a Glade until what it does there must go on, in seconds. Then it goes home and leaves that Glade alone.</summary>
    [Export] public int StallSeconds { get; set; }

    /// <summary>How long they leave a Glade or an event alone that they gave up, in seconds.</summary>
    [Export] public int RestSeconds { get; set; }

    /// <summary>How long before a Storm people have to be on their way home, in seconds.</summary>
    [Export] public int StormSeconds { get; set; }

    /// <summary>How much of a Good they spend abroad at most, in thousandths of what they have.</summary>
    [Export] public int SpendPerMille { get; set; }

    /// <summary>How near something hostile has to be for a crew to run, in metres.</summary>
    [Export] public float FleeMeters { get; set; }

    /// <summary>How far from an HQ its town goes, in metres.</summary>
    [Export] public float TownMeters { get; set; }

    /// <summary>How many fighters they want for each creature before they go for it.</summary>
    [Export] public int FightersPerCreature { get; set; }

    /// <summary>What a Glade, an event or a gift has to bring over what it costs, in thousandths of that.</summary>
    [Export] public int MarginPerMille { get; set; }

    /// <summary>How many beds they keep free of those they could promise to strangers.</summary>
    [Export] public int KeptBeds { get; set; }

    /// <summary>What Renown is worth to a Side that is as good as there, or that has to keep a rival from it, in thousandths of the usual.</summary>
    [Export] public int CloseRenownPerMille { get; set; }

    /// <summary>From the easiest on.</summary>
    [Export] public BotCharacterDefinition[] Levels { get; set; } = [];

    /// <summary>The level of a Bot that was given none.</summary>
    [Export] public string Usual { get; set; } = "";

    public FieldBotRecord ToRecord() => new()
    {
        LookSeconds = LookSeconds,
        Guesses = Guesses?.ToRecord() ?? new WorthGuessRecord(),
        HandCredits = HandCredits,
        HomeHands = HomeHands,
        AwayPerMille = AwayPerMille,
        ReachMeters = ReachMeters,
        FirstSeconds = FirstSeconds,
        StallSeconds = StallSeconds,
        RestSeconds = RestSeconds,
        StormSeconds = StormSeconds,
        SpendPerMille = SpendPerMille,
        FleeMeters = FleeMeters,
        TownMeters = TownMeters,
        FightersPerCreature = FightersPerCreature,
        MarginPerMille = MarginPerMille,
        KeptBeds = KeptBeds,
        CloseRenownPerMille = CloseRenownPerMille,
        Levels = [.. Levels.Select(level => level.ToRecord())],
        Usual = new DefinitionId(Usual),
    };
}
