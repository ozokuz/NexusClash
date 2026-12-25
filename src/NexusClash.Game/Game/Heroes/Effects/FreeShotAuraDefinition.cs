using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: friendly Units of some kinds nearby fire some shots for free.</summary>
[GlobalClass]
public sealed partial class FreeShotAuraDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float Chance { get; set; }
    /// <summary>The ids of the Units it works on.</summary>
    [Export] public string[] Units { get; set; } = [];

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new FreeShotAura(Radius, Chance, AuthoredIds.ToIds(Units));
}
