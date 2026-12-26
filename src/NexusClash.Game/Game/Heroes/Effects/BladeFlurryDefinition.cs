using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast: hits every enemy Unit nearby, then the weakest of them once more.</summary>
[GlobalClass]
public sealed partial class BladeFlurryDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export, Paced(PacedBy.Damage)] public int Damage { get; set; }
    /// <summary>What the one with the least HP then takes on top.</summary>
    [Export, Paced(PacedBy.Damage)] public int WeakestDamage { get; set; }

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new BladeFlurry(Radius, Damage, WeakestDamage);
}
