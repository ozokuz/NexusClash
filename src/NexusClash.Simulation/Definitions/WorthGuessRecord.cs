namespace NexusClash.Simulation.Definitions;

/// <summary>What Bots reckon things are worth that have no price, in Credits, wherever a Glade or a Map event offers them.</summary>
public sealed record WorthGuessRecord
{
    /// <summary>Something that is good for something, though they can't say for how much.</summary>
    public int OddCredits { get; init; }

    /// <summary>One more person of their own.</summary>
    public int PersonCredits { get; init; }

    /// <summary>One point of Renown.</summary>
    public int RenownCredits { get; init; }

    /// <summary>One point of Knowledge.</summary>
    public int KnowledgeCredits { get; init; }

    /// <summary>One creature that is let loose on them, one blow, one Storm: so much less.</summary>
    public int HarmCredits { get; init; }

    /// <summary>A building that somebody else put up for them, in thousandths of what its Goods are worth.</summary>
    public int BuildingPerMille { get; init; }

    /// <summary>Goods that are still in the ground, in thousandths of their price.</summary>
    public int YieldPerMille { get; init; }

    /// <summary>What harms one rival, in thousandths of what the same is worth to the rival.</summary>
    public int RivalPerMille { get; init; }

    /// <summary>How many people they reckon a home holds.</summary>
    public int HomePeople { get; init; }

    /// <summary>How often they count on something that comes again and again.</summary>
    public int MostRepeats { get; init; }

    /// <summary>What it is worth to be told of a Glade, in thousandths of something odd.</summary>
    public int HintPerMille { get; init; }

    /// <summary>For how many minutes they reckon with something that never ends.</summary>
    public int LongestMinutes { get; init; }
}
