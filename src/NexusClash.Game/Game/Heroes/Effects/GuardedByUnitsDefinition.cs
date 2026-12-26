using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: own Units of some kinds nearby deal more damage, and the Idle fighters among them charge whoever hits the Hero.</summary>
[GlobalClass]
public sealed partial class GuardedByUnitsDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    /// <summary>The share of 1 more damage they deal.</summary>
    [Export] public float DamageBonus { get; set; }
    /// <summary>The ids of the Units that guard it.</summary>
    [Export] public string[] Units { get; set; } = [];

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new GuardedByUnits(Radius, 1f + DamageBonus, AuthoredIds.ToIds(Units));
}
