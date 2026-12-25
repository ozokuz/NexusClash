using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast: the Hero leaps to a point.</summary>
[GlobalClass]
public sealed partial class LeapToPointDefinition : AbilityEffectDefinition
{
    /// <summary>Metres per second.</summary>
    [Export] public float Speed { get; set; }
    [Export] public bool OverBuildings { get; set; }
    [Export] public bool OverCliffs { get; set; }

    public override AbilityEffect ToRecord() => new LeapToPoint(Speed, OverBuildings, OverCliffs);
}
