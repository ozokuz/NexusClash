using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast: the Side's Units of some kinds nearby block every shot for a while and move slowly.</summary>
[GlobalClass]
public sealed partial class BlockShotsDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float Seconds { get; set; }
    [Export] public float MoveFactor { get; set; }
    /// <summary>The ids of the Units it works on.</summary>
    [Export] public string[] Units { get; set; } = [];

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new BlockShots(Radius, Seconds, MoveFactor, AuthoredIds.ToIds(Units));
}
