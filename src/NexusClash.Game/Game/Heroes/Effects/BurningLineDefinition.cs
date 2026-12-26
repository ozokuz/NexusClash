using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast in a direction: a line hits every enemy on it, and its ground burns for a while.</summary>
[GlobalClass]
public sealed partial class BurningLineDefinition : AbilityEffectDefinition
{
    [Export] public float Width { get; set; }
    [Export] public float Length { get; set; }
    [Export, Paced(PacedBy.Damage)] public int Damage { get; set; }
    /// <summary>How long the ground burns.</summary>
    [Export] public float Seconds { get; set; }
    /// <summary>The time between two hits of the burning ground.</summary>
    [Export] public float PulseSeconds { get; set; }
    [Export, Paced(PacedBy.Damage)] public int PulseDamage { get; set; }

    public override AbilityEffect ToRecord() => new BurningLine(Width, Length, Damage, Seconds, PulseSeconds, PulseDamage);
}
