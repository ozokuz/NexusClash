using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="RaiseRow"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class RaiseRowDefinition : EventEffectDefinition
{
    /// <summary>The id of the building that stands in the row.</summary>
    [Export] public string Building { get; set; } = string.Empty;
    [Export] public int Count { get; set; } = 9;
    [Export] public int Spacing { get; set; } = 9;

    public override EventEffect ToRecord() => new RaiseRow(new DefinitionId(Building), Count, Spacing);
}
