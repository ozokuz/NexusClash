using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: other friendly Units deal more damage to what the Hero struck.</summary>
[GlobalClass]
public sealed partial class FocusDamageDefinition : AbilityEffectDefinition
{
    [Export] public float DamageBonus { get; set; }
    [Export] public float Seconds { get; set; }

    public override AbilityEffect ToRecord() => new FocusDamage(DamageBonus, Seconds);
}
