using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: the Side pays less of something it pays in Credits, in time or in speed.</summary>
[GlobalClass]
public sealed partial class LowerCostDefinition : AbilityEffectDefinition
{
    [Export] public LoweredCost Cost { get; set; }
    /// <summary>What is left of it, in thousandths.</summary>
    [Export] public int PerMille { get; set; }
    /// <summary>How near the Hero a building must be, in metres; 0 for wherever it is.</summary>
    [Export] public float Radius { get; set; }

    public override AbilityEffect ToRecord() => new LowerCost(Cost, PerMille, Radius);
}
