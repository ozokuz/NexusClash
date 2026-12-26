using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored: what a building makes air of. <see cref="AirSupplyRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class AirSupplyDefinition : Resource
{
    [Export] public string Good { get; set; } = string.Empty;

    /// <summary>For how many seconds of breathing one lasts.</summary>
    [Export] public int Seconds { get; set; }

    /// <summary>How many it keeps for each batch its In-tray is sized for.</summary>
    [Export] public int Batch { get; set; }

    public AirSupplyRecord ToRecord() => new(new DefinitionId(Good), Seconds, Batch);
}
