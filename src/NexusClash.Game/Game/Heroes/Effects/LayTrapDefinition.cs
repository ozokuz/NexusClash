using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast at a point: a trap that enemies don't see, which hurts the first of them that comes near.</summary>
[GlobalClass]
public sealed partial class LayTrapDefinition : AbilityEffectDefinition
{
    /// <summary>How near an enemy Unit sets it off, in metres.</summary>
    [Export] public float Radius { get; set; }
    /// <summary>How long after it is laid it is ready.</summary>
    [Export] public float ArmSeconds { get; set; }
    /// <summary>How many a Side has at most.</summary>
    [Export] public int MaxTraps { get; set; }
    [Export, Paced(PacedBy.Damage)] public int Damage { get; set; }
    /// <summary>What it does to the Unit besides.</summary>
    [Export] public UnitConditionDefinition[] Conditions { get; set; } = [];

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new LayTrap(Radius, ArmSeconds, MaxTraps, Damage, [.. Conditions.Select(condition => condition.ToRecord())]);
}
