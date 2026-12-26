using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast at a point: rockets land around it, more of them the more armour the Hero has, and each hurts enemies close to it.</summary>
[GlobalClass]
public sealed partial class RocketVolleyDefinition : AbilityEffectDefinition
{
    [Export] public int Rockets { get; set; }
    /// <summary>How much armour adds one more rocket.</summary>
    [Export] public int ArmourPerRocket { get; set; }
    /// <summary>How far from the point they land at most, in metres.</summary>
    [Export] public float SpreadRadius { get; set; }
    /// <summary>How far around where it lands each one hurts, in metres.</summary>
    [Export] public float BlastRadius { get; set; }
    [Export, Paced(PacedBy.Damage)] public int Damage { get; set; }

    public override float Reach => SpreadRadius;

    public override AbilityEffect ToRecord() => new RocketVolley(Rockets, ArmourPerRocket, SpreadRadius, BlastRadius, Damage);
}
