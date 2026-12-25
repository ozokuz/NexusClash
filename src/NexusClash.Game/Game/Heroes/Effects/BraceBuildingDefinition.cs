using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on a building: it loses no HP to attacks for a while and does no work.</summary>
[GlobalClass]
public sealed partial class BraceBuildingDefinition : AbilityEffectDefinition
{
    [Export] public float Seconds { get; set; }

    public override AbilityEffect ToRecord() => new BraceBuilding(Seconds);
}
