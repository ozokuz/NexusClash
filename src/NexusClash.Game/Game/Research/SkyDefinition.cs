using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Research;

/// <summary>What an Observatory learns from the Weather, and what it risks for it. <see cref="SkyRecord"/> has it in full.</summary>
[GlobalClass]
public sealed partial class SkyDefinition : Resource
{
    [Export] public int OmenKnowledge { get; set; }
    [Export] public int StormKnowledge { get; set; }

    /// <summary>How likely an open dome is hit in a Storm, in percent.</summary>
    [Export(PropertyHint.Range, "0,100")] public int HitPercent { get; set; }

    /// <summary>What a hit takes off the building and off everyone in it, in percent of their full HP.</summary>
    [Export(PropertyHint.Range, "0,100")] public int HitHarm { get; set; }

    public SkyRecord ToRecord() => new(OmenKnowledge, StormKnowledge, HitPercent * 10, HitHarm);
}
