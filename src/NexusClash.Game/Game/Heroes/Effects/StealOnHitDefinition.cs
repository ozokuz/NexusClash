using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: each hit of the Hero takes a little of what the target's Side has most of.</summary>
[GlobalClass]
public sealed partial class StealOnHitDefinition : AbilityEffectDefinition
{
    [Export] public int Amount { get; set; }

    public override AbilityEffect ToRecord() => new StealOnHit(Amount);
}
