using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast at a point: enemies in a circle there take damage in pulses for a while, and may attack slower. It may give sight, and be sent on.</summary>
[GlobalClass]
public sealed partial class DamageStormDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float Seconds { get; set; }
    [Export] public float PulseSeconds { get; set; }
    [Export, Paced(PacedBy.Damage)] public int Damage { get; set; }

    /// <summary>How fast enemies in it attack, as a share of their own rate.</summary>
    [Export] public float AttackFactor { get; set; } = 1f;

    /// <summary>How far the Team sees from its middle, in metres; 0 for not at all.</summary>
    [Export] public float SightRange { get; set; }

    /// <summary>How fast it goes where another cast sends it, in metres per second; 0 when it stays where it is.</summary>
    [Export] public float MoveSpeed { get; set; }

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new DamageStorm(Radius, Seconds, PulseSeconds, Damage)
    {
        AttackFactor = AttackFactor,
        SightRange = SightRange,
        MoveSpeed = MoveSpeed,
    };
}
