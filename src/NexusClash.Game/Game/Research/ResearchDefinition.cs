using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Research;

/// <summary>Editor-authored research of a Match mode.</summary>
[GlobalClass]
public sealed partial class ResearchDefinition : Resource
{
    /// <summary>What every Faction can learn, each after all that it needs.</summary>
    [Export] public TechnologyDefinition[] Technologies { get; set; } = [];

    /// <summary>The number of the first Tier whose technologies everybody hears of by name as soon as a Side begins with one.</summary>
    [Export] public int AnnouncedFromTier { get; set; }

    /// <summary>What a Side still pays of what is left of a technology once it has its Breakthrough, in thousandths.</summary>
    [Export] public int BreakthroughPerMille { get; set; }

    [Export] public HearsayDefinition? Hearsay { get; set; }

    /// <summary>How many Tiers below a Side a technology has to be for it to be studied faster; 0 for never.</summary>
    [Export] public int OldAfterTiers { get; set; }

    /// <summary>How fast a Side studies such a one, in thousandths of the usual.</summary>
    [Export] public int OldSpeedPerMille { get; set; }

    /// <summary>How long a crew takes to copy a paper; 0 when nobody copies any.</summary>
    [Export] public int CopySeconds { get; set; }

    /// <summary>What expeditions bring home; null when there is nothing to find.</summary>
    [Export] public SampleDefinition? Samples { get; set; }

    public ResearchRecord ToRecord() => new()
    {
        Technologies = [.. Array.ConvertAll(Technologies, technology => technology.ToRecord())],
        AnnouncedFromTier = AnnouncedFromTier,
        BreakthroughPerMille = BreakthroughPerMille,
        Hearsay = Hearsay?.ToRecord(),
        OldAfterTiers = OldAfterTiers,
        OldSpeedPerMille = OldSpeedPerMille,
        CopySeconds = CopySeconds,
        Samples = Samples?.ToRecord(),
    };
}
