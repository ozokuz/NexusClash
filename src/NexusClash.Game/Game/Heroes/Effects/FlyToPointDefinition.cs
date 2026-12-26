using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast at a point in sight: the Hero flies there unhurt and hits enemies where it lands.</summary>
[GlobalClass]
public sealed partial class FlyToPointDefinition : AbilityEffectDefinition
{
    /// <summary>Metres per second.</summary>
    [Export] public float Speed { get; set; }
    [Export] public float BlastRadius { get; set; }
    [Export, Paced(PacedBy.Damage)] public int Damage { get; set; }

    public override float Reach => BlastRadius;

    public override AbilityEffect ToRecord() => new FlyToPoint(Speed, BlastRadius, Damage);
}
