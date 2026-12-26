using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: the Side's own buildings that are destroyed near the Hero blow up and hurt only enemies, and so does the explosion of a Cranked one.</summary>
[GlobalClass]
public sealed partial class RiggedBuildingsDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    /// <summary>How far from the building's edge it hurts, in metres.</summary>
    [Export] public float BlastRadius { get; set; }
    [Export, Paced(PacedBy.Damage)] public int Damage { get; set; }

    public override AbilityEffect ToRecord() => new RiggedBuildings(Radius, BlastRadius, Damage);
}
