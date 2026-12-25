using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast: enemy Units nearby are dragged towards the Hero.</summary>
[GlobalClass]
public sealed partial class MagnetPullDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float Seconds { get; set; }
    [Export] public float Speed { get; set; }

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new MagnetPull(Radius, Seconds, Speed);
}
