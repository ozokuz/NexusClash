using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored Unit that can crew a building, and how much faster the building works for each one inside.</summary>
[GlobalClass]
public sealed partial class CrewMemberDefinition : Resource
{
    /// <summary>The id of the Unit.</summary>
    [Export] public string Unit { get; set; } = string.Empty;

    /// <summary>The share of the building's full speed each one inside adds.</summary>
    [Export] public float Speed { get; set; }

    public CrewMemberRecord ToRecord() => new(new DefinitionId(Unit), Speed);
}
