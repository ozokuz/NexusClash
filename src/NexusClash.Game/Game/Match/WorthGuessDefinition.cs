using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored numbers of what Bots reckon things are worth that have no price. <see cref="WorthGuessRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class WorthGuessDefinition : Resource
{
    /// <summary>Something that is good for something, though they can't say for how much.</summary>
    [Export] public int OddCredits { get; set; }

    /// <summary>One more person of their own.</summary>
    [Export] public int PersonCredits { get; set; }

    /// <summary>One point of Renown.</summary>
    [Export] public int RenownCredits { get; set; }

    /// <summary>One point of Knowledge.</summary>
    [Export] public int KnowledgeCredits { get; set; }

    /// <summary>One creature that is let loose on them, one blow, one Storm: so much less.</summary>
    [Export] public int HarmCredits { get; set; }

    /// <summary>A building that somebody else put up for them, in thousandths of what its Goods are worth.</summary>
    [Export] public int BuildingPerMille { get; set; }

    /// <summary>Goods that are still in the ground, in thousandths of their price.</summary>
    [Export] public int YieldPerMille { get; set; }

    /// <summary>What harms one rival, in thousandths of what the same is worth to the rival.</summary>
    [Export] public int RivalPerMille { get; set; }

    /// <summary>For how many minutes they reckon with something that never ends.</summary>
    [Export] public int LongestMinutes { get; set; }

    /// <summary>How many people they reckon a home holds.</summary>
    [Export] public int HomePeople { get; set; }

    /// <summary>How often they count on something that comes again and again.</summary>
    [Export] public int MostRepeats { get; set; }

    /// <summary>What it is worth to be told of a Glade, in thousandths of something odd.</summary>
    [Export] public int HintPerMille { get; set; }

    public WorthGuessRecord ToRecord() => new()
    {
        OddCredits = OddCredits,
        PersonCredits = PersonCredits,
        RenownCredits = RenownCredits,
        KnowledgeCredits = KnowledgeCredits,
        HarmCredits = HarmCredits,
        BuildingPerMille = BuildingPerMille,
        YieldPerMille = YieldPerMille,
        RivalPerMille = RivalPerMille,
        LongestMinutes = LongestMinutes,
        HomePeople = HomePeople,
        MostRepeats = MostRepeats,
        HintPerMille = HintPerMille,
    };
}
