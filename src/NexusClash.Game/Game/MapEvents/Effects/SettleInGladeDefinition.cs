using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Makes what stands in the middle of the Glade a building of the winner. <see cref="SettleInGlade"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SettleInGladeDefinition : EventEffectDefinition
{
    /// <summary>The id of the building, which covers as many cells.</summary>
    [Export] public string Building { get; set; } = string.Empty;

    /// <summary>That building, for texts that tell what it does (<see cref="DataText"/>).</summary>
    public BuildingDefinition? Stands => BuildingCatalog.Default.Find(new DefinitionId(Building));

    public override EventEffect ToRecord() => new SettleInGlade(new DefinitionId(Building));
}
