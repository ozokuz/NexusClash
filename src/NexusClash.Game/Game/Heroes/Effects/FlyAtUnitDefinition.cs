using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on an enemy Unit: the Hero flies at it and strikes it harder the further it flew.</summary>
[GlobalClass]
public sealed partial class FlyAtUnitDefinition : AbilityEffectDefinition
{
    /// <summary>Metres per second.</summary>
    [Export] public float Speed { get; set; }
    /// <summary>How near the Unit's edge has to be where the Hero lands, in metres.</summary>
    [Export] public float HitReach { get; set; }
    [Export, Paced(PacedBy.Damage)] public int Damage { get; set; }
    /// <summary>How much more it does for each metre flown.</summary>
    [Export, Paced(PacedBy.DamageRate)] public float DamagePerMetre { get; set; }
    /// <summary>What it does to the Unit besides.</summary>
    [Export] public UnitConditionDefinition[] Conditions { get; set; } = [];

    public override AbilityEffect ToRecord() => new FlyAtUnit(Speed, HitReach, Damage, DamagePerMetre, [.. Conditions.Select(condition => condition.ToRecord())]);
}
