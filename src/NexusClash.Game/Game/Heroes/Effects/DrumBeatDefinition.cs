using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Active: friendly Units nearby attack faster while the Hero drums, which keeps it from attacking.</summary>
[GlobalClass]
public sealed partial class DrumBeatDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float AttackFactor { get; set; }
    /// <summary>The ids of the Units it helps.</summary>
    [Export] public string[] Units { get; set; } = [];

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new DrumBeat(Radius, AttackFactor, AuthoredIds.ToIds(Units));
}
