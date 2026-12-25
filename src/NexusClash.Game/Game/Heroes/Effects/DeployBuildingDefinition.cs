using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast at a point: a building stands there at once, for a while.</summary>
[GlobalClass]
public sealed partial class DeployBuildingDefinition : AbilityEffectDefinition
{
    /// <summary>The id of the building it puts up.</summary>
    [Export] public string Building { get; set; } = string.Empty;
    [Export] public float Seconds { get; set; }

    public override AbilityEffect ToRecord() => new DeployBuilding(new DefinitionId(Building), Seconds);
}
