using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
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
    [Export] public int Count { get; set; }
    [Export] public int Spacing { get; set; }

    /// <summary>That building, for texts that tell what it does (<see cref="DataText"/>).</summary>
    public BuildingDefinition? Stands => BuildingCatalog.Default.Find(new DefinitionId(Building));

    public override EventEffect ToRecord() => new RaiseRow(new DefinitionId(Building), Count, Spacing);
}
