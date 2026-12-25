using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast: puts conditions on Units round the Hero or a point, and may push them away from it.</summary>
[GlobalClass]
public sealed partial class AffectUnitsDefinition : AbilityEffectDefinition
{
    [Export] public AffectedUnits Affected { get; set; }
    [Export] public float Radius { get; set; }

    /// <summary>The ids of the Units it works on; all of them when empty.</summary>
    [Export] public string[] Units { get; set; } = [];
    [Export] public UnitConditionDefinition[] Conditions { get; set; } = [];

    /// <summary>How far it pushes them, in metres; 0 when it doesn't.</summary>
    [Export] public float PushMetres { get; set; }

    /// <summary>How fast a pushed Unit goes, in metres per second.</summary>
    [Export] public float PushSpeed { get; set; }

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() =>
        new AffectUnits(Affected, Radius, AuthoredIds.ToIds(Units), [.. Conditions.Select(condition => condition.ToRecord())], PushMetres, PushSpeed);
}
