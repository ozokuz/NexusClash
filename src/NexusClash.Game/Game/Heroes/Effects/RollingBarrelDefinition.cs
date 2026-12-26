using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast in a direction: a barrel rolls until something is in its way and blows up there.</summary>
[GlobalClass]
public sealed partial class RollingBarrelDefinition : AbilityEffectDefinition
{
    /// <summary>How far it rolls at most, in metres.</summary>
    [Export] public float Length { get; set; }
    /// <summary>Metres per second.</summary>
    [Export] public float Speed { get; set; }
    /// <summary>How wide it is from its middle, in metres: what comes this near is in its way.</summary>
    [Export] public float Radius { get; set; }
    [Export] public float BlastRadius { get; set; }
    [Export, Paced(PacedBy.Damage)] public int Damage { get; set; }

    public override float Reach => BlastRadius;

    public override AbilityEffect ToRecord() => new RollingBarrel(Length, Speed, Radius, BlastRadius, Damage);
}
