using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on an enemy Unit: a bomb sticks to it, goes where it goes and blows up after a while.</summary>
[GlobalClass]
public sealed partial class StickyBombDefinition : AbilityEffectDefinition
{
    [Export] public float Seconds { get; set; }
    /// <summary>What it does to the Unit it sticks to.</summary>
    [Export, Paced(PacedBy.Damage)] public int Damage { get; set; }
    [Export] public float BlastRadius { get; set; }
    /// <summary>What it does to other enemies within <see cref="BlastRadius"/>.</summary>
    [Export, Paced(PacedBy.Damage)] public int NearDamage { get; set; }

    public override float Reach => BlastRadius;

    public override AbilityEffect ToRecord() => new StickyBomb(Seconds, Damage, BlastRadius, NearDamage);
}
