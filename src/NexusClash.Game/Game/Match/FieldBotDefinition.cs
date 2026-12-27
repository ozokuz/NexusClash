using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored numbers by which Bots go about Glades, Map events and neutral peoples in a mode without a Market, and their levels. <see cref="FieldBotRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class FieldBotDefinition : Resource
{
    /// <summary>How long it is from one look round to the next, in seconds.</summary>
    [Export] public float LookSeconds { get; set; }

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

    /// <summary>How long a way on foot is, in thousandths of the straight line.</summary>
    [Export] public int WayPerMille { get; set; }

    /// <summary>How long the way to a fight is reckoned, in thousandths of what it takes one of them: they don't all come at once.</summary>
    [Export] public int FightersWayPerMille { get; set; }

    /// <summary>How much farther away one with its hands full counts, in metres: it is seldom any use abroad.</summary>
    [Export] public float FullHandsMeters { get; set; }

    /// <summary>How long a crowd has to be there longer than a show, as not all of it comes at once, in seconds.</summary>
    [Export] public int CrowdSeconds { get; set; }

    /// <summary>The least they reckon it takes to get through a Cover, in seconds, whatever its kind.</summary>
    [Export] public int LeastCuttingSeconds { get; set; }

    /// <summary>What a trip takes besides the way, in seconds.</summary>
    [Export] public int HandlingSeconds { get; set; }

    /// <summary>How many they send to put up a building at most: most of that time goes on the way.</summary>
    [Export] public int MostBuilders { get; set; }

    /// <summary>How much of its health a Hero needs for a fight of its own, in thousandths.</summary>
    [Export] public int HeroHpPerMille { get; set; }

    /// <summary>How near the HQ a herd has to be to be caught there, in thousandths of the way at which it can be.</summary>
    [Export] public int DrivePerMille { get; set; }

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
        WayPerMille = WayPerMille,
        FightersWayPerMille = FightersWayPerMille,
        FullHandsMeters = FullHandsMeters,
        CrowdSeconds = CrowdSeconds,
        LeastCuttingSeconds = LeastCuttingSeconds,
        HandlingSeconds = HandlingSeconds,
        MostBuilders = MostBuilders,
        HeroHpPerMille = HeroHpPerMille,
        DrivePerMille = DrivePerMille,
        Levels = [.. Levels.Select(level => level.ToRecord())],
        Usual = new DefinitionId(Usual),
    };
}
