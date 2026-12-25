using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast at a point: a portal at the Hero and one there are linked for a while.</summary>
[GlobalClass]
public sealed partial class PortalPairDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float Seconds { get; set; }

    /// <summary>How far from the other mouth a Unit may come out, in metres, nearest first.</summary>
    [Export] public float[] ExitRings { get; set; } = [];

    /// <summary>How many places round each ring a Unit may come out at.</summary>
    [Export] public int ExitSteps { get; set; }

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new PortalPair(Radius, Seconds, [.. ExitRings], ExitSteps);
}
