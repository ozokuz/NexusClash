using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast: the Side's buildings near the Hero that have a Crank are Cranked for a while without losing HP.</summary>
[GlobalClass]
public sealed partial class KickCranksDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float Seconds { get; set; }

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new KickCranks(Radius, Seconds);
}
