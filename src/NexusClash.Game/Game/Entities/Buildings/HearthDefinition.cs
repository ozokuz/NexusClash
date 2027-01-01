using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored: the fire of a building. <see cref="HearthRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class HearthDefinition : Resource
{
    /// <summary>The id of the Good it burns, and how long one lasts, in seconds.</summary>
    [Export] public string Good { get; set; } = string.Empty;
    [Export] public int Seconds { get; set; }

    /// <summary>How many its In-tray keeps for each batch it is sized for.</summary>
    [Export] public int Batch { get; set; }

    public HearthRecord ToRecord() => new(new DefinitionId(Good), Seconds, Batch);
}
