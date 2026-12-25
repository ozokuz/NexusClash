using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast: the contract the Side has signed is due later.</summary>
[GlobalClass]
public sealed partial class PostponeContractDefinition : AbilityEffectDefinition
{
    [Export] public float Seconds { get; set; }

    public override AbilityEffect ToRecord() => new PostponeContract(Seconds);
}
