using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: every enemy Unit the Hero hits gets conditions.</summary>
[GlobalClass]
public sealed partial class ConditionsOnHitDefinition : AbilityEffectDefinition
{
    [Export] public UnitConditionDefinition[] Conditions { get; set; } = [];

    public override AbilityEffect ToRecord() => new ConditionsOnHit([.. Conditions.Select(condition => condition.ToRecord())]);
}
