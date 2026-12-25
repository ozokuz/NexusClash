using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: Retraining goes faster in all the Side's buildings.</summary>
[GlobalClass]
public sealed partial class RetrainSpeedDefinition : AbilityEffectDefinition
{
    [Export] public float Factor { get; set; }

    public override AbilityEffect ToRecord() => new RetrainSpeed(Factor);
}
