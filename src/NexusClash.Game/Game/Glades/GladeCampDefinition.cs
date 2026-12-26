using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Glades;

/// <summary>Editor-authored rules of Camps. <see cref="GladeCampRecord"/> has them in full.</summary>
[GlobalClass]
public sealed partial class GladeCampDefinition : Resource
{
    /// <summary>The id of the building that is the Camp.</summary>
    [Export] public string Building { get; set; } = string.Empty;

    /// <summary>How many of a crew make the bar fill faster.</summary>
    [Export] public int MostAtWork { get; set; } = 1;

    /// <summary>How long a bar stands after its crew left, in seconds.</summary>
    [Export] public int StandsSeconds { get; set; }

    public GladeCampRecord ToRecord() => new() { Building = new DefinitionId(Building), MostAtWork = MostAtWork, StandsSeconds = StandsSeconds };
}
