using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast: the Side's Units of some kinds nearby move and fire faster, then slower for as long again.</summary>
[GlobalClass]
public sealed partial class OverclockBurstDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float Seconds { get; set; }
    [Export] public float MoveFactor { get; set; }
    [Export] public float FireFactor { get; set; }
    [Export] public float TiredFactor { get; set; }
    /// <summary>The ids of the Units it works on.</summary>
    [Export] public string[] Units { get; set; } = [];

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new OverclockBurst(Radius, Seconds, MoveFactor, FireFactor, TiredFactor, AuthoredIds.ToIds(Units));
}
