using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Active: the Hero stands as a wall that blocks the way and takes enemy shots.</summary>
[GlobalClass]
public sealed partial class StandAsWallDefinition : AbilityEffectDefinition
{
    [Export] public float Width { get; set; }
    [Export] public float Depth { get; set; }

    public override AbilityEffect ToRecord() => new StandAsWall(Width, Depth);
}
