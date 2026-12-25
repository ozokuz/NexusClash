using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast at a point: a portal at the Hero and one there are linked for a while.</summary>
[GlobalClass]
public sealed partial class PortalPairDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float Seconds { get; set; }

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new PortalPair(Radius, Seconds);
}
