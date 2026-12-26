using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on an enemy Unit: for a while the Hero and that Unit can only attack each other.</summary>
[GlobalClass]
public sealed partial class ChallengeUnitDefinition : AbilityEffectDefinition
{
    [Export] public float Seconds { get; set; }

    public override AbilityEffect ToRecord() => new ChallengeUnit(Seconds);
}
