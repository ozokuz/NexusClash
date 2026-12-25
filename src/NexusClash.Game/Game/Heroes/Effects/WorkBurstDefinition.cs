using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on a building: it works faster for a while, then rests.</summary>
[GlobalClass]
public sealed partial class WorkBurstDefinition : AbilityEffectDefinition
{
    [Export] public float Factor { get; set; }
    [Export] public float Seconds { get; set; }
    [Export] public float RestSeconds { get; set; }

    public override AbilityEffect ToRecord() => new WorkBurst(Factor, Seconds, RestSeconds);
}
