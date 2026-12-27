using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Wishes;

namespace NexusClash.Peoples.Wishes;

/// <summary>A lamp at every crossing. <see cref="LightCrossings"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LightCrossingsDefinition : PeopleWishDefinition
{
    /// <summary>The id of the building.</summary>
    [Export] public string Lamp { get; set; } = string.Empty;

    /// <summary>How far from a crossing it may stand, and how far its light goes, in metres.</summary>
    [Export] public float Reach { get; set; }

    public override PeopleWish ToRecord() => new LightCrossings(new DefinitionId(Lamp), Reach);
}
