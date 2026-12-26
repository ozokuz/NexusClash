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

    public ResearchRecord ToRecord() => new()
    {
        Technologies = [.. Array.ConvertAll(Technologies, technology => technology.ToRecord())],
        AnnouncedFromTier = AnnouncedFromTier,
    };
}
