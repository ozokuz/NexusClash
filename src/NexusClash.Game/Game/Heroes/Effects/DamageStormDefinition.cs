using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast at a point: enemies in a circle there take damage in pulses for a while.</summary>
[GlobalClass]
public sealed partial class DamageStormDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float Seconds { get; set; }
    [Export] public float PulseSeconds { get; set; }
    [Export] public int Damage { get; set; }

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new DamageStorm(Radius, Seconds, PulseSeconds, Damage);
}
