using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Factions;

/// <summary>Editor-authored pair of buildings that fit each other as neighbours (<see cref="NeighboursDefinition"/>), by their ids in either order.</summary>
[GlobalClass]
public sealed partial class FittingPairDefinition : Resource
{
    [Export] public string One { get; set; } = string.Empty;
    [Export] public string Other { get; set; } = string.Empty;

    public FittingPair ToRecord() => new(new DefinitionId(One), new DefinitionId(Other));
}
