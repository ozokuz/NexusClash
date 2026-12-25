using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on a building: the Side's Workers nearby drop their work to build or repair it.</summary>
[GlobalClass]
public sealed partial class CallBuildersDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float RepairHpPerSecond { get; set; }

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new CallBuilders(Radius, RepairHpPerSecond);
}
