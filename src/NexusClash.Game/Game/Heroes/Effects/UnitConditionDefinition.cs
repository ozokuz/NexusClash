using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Editor-authored numbers of one condition an ability puts on Units.</summary>
[GlobalClass]
public sealed partial class UnitConditionDefinition : Resource
{
    [Export] public UnitConditionKind Kind { get; set; }

    /// <summary>How long it lasts; 0 for as long as the Unit lives.</summary>
    [Export] public float Seconds { get; set; }

    /// <summary>The factor on what it changes, or how much armour it gives. Stunned and Silenced have none.</summary>
    [Export] public float Strength { get; set; } = 1f;

    public UnitCondition ToRecord() => new(Kind, Seconds > 0f ? Seconds : UnitCondition.Forever, Strength);
}
