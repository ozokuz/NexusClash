using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: friendly Workers nearby gather and build faster.</summary>
[GlobalClass]
public sealed partial class WorkerSpeedAuraDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float Factor { get; set; }

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new WorkerSpeedAura(Radius, Factor);
}
