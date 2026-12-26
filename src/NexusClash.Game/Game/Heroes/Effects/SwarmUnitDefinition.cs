using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on an enemy Unit: a cloud follows it, hurts it once a second and shortens its sight.</summary>
[GlobalClass]
public sealed partial class SwarmUnitDefinition : AbilityEffectDefinition
{
    [Export] public float Seconds { get; set; }
    [Export, Paced(PacedBy.Damage)] public int DamagePerSecond { get; set; }
    /// <summary>How far the Unit still sees, in metres.</summary>
    [Export] public float SightRange { get; set; }

    public override AbilityEffect ToRecord() => new SwarmUnit(Seconds, DamagePerSecond, SightRange);
}
