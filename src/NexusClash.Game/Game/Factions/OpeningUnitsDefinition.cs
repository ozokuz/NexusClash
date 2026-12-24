using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Factions;

/// <summary>Editor-authored entry of a Faction's opening Units: how many of one Unit a Side opens with.</summary>
[GlobalClass]
public sealed partial class OpeningUnitsDefinition : Resource
{
    /// <summary>The id of the Unit.</summary>
    [Export] public string Unit { get; set; } = string.Empty;

    [Export] public int Count { get; set; }

    public OpeningUnits ToRecord() => new(new DefinitionId(Unit), Count);
}
