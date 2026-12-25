using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: friendly buildings nearby work faster.</summary>
[GlobalClass]
public sealed partial class WorkSpeedAuraDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float Factor { get; set; }
    /// <summary>The ids of the buildings it works on; empty for every building.</summary>
    [Export] public string[] Buildings { get; set; } = [];

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new WorkSpeedAura(Radius, Factor, AuthoredIds.ToIds(Buildings));
}
