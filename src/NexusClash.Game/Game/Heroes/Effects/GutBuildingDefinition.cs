using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on a finished enemy building: it loses HP while the Hero stands beside it, and once that is done it stops working until it is back at full HP.</summary>
[GlobalClass]
public sealed partial class GutBuildingDefinition : AbilityEffectDefinition
{
    /// <summary>How long the Hero has to stand there.</summary>
    [Export] public float Seconds { get; set; }
    /// <summary>The share of its full HP the building loses in that time.</summary>
    [Export] public float HpShareLost { get; set; }

    public override AbilityEffect ToRecord() => new GutBuilding(Seconds, HpShareLost);
}
