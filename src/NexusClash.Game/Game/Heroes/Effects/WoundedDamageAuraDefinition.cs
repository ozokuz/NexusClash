using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: friendly Units of some kinds nearby deal more damage the lower their HP.</summary>
[GlobalClass]
public sealed partial class WoundedDamageAuraDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float MaxBonus { get; set; }
    /// <summary>The ids of the Units it works on.</summary>
    [Export] public string[] Units { get; set; } = [];

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new WoundedDamageAura(Radius, MaxBonus, AuthoredIds.ToIds(Units));
}
