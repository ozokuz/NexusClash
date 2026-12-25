using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: after a while without fighting, the next hit does nothing to the Hero, and it strikes back at an attacker beside it.</summary>
[GlobalClass]
public sealed partial class RiposteDefinition : AbilityEffectDefinition
{
    /// <summary>How long the Hero must neither hit nor be hit.</summary>
    [Export] public float QuietSeconds { get; set; }
    /// <summary>How near the attacker must be for the Hero to strike back.</summary>
    [Export] public float StrikeReach { get; set; }
    /// <summary>What it strikes back with, as a share of its own attack's damage.</summary>
    [Export] public float DamageFactor { get; set; }

    public override AbilityEffect ToRecord() => new Riposte(QuietSeconds, StrikeReach, DamageFactor);
}
