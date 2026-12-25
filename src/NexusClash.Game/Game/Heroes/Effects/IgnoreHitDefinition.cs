using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: the first hit on the Hero after a while without damage does nothing.</summary>
[GlobalClass]
public sealed partial class IgnoreHitDefinition : AbilityEffectDefinition
{
    /// <summary>How long without damage it takes.</summary>
    [Export] public float AfterSeconds { get; set; }

    public override float RechargeSeconds => AfterSeconds;

    public override AbilityEffect ToRecord() => new IgnoreHit(AfterSeconds);
}
