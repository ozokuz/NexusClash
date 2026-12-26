using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Research;

/// <summary>Editor-authored samples of a Match mode. <see cref="SampleRecord"/> has them in full.</summary>
[GlobalClass]
public sealed partial class SampleDefinition : Resource
{
    /// <summary>The id of the Good they are.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    /// <summary>What one is worth where somebody studies.</summary>
    [Export] public int Knowledge { get; set; }

    /// <summary>How many a building keeps beside those who study.</summary>
    [Export] public int Room { get; set; }

    public SampleRecord ToRecord() => new(new DefinitionId(Good), Knowledge, Room);
}
