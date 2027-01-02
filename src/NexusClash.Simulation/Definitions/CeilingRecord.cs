namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The ceiling over a world under the ground. What holds it up is cover by area (<see cref="CoverRecord"/>): rock that stands, props, and every finished building over itself. In a Storm some of it
/// comes down where nothing holds it, as <see cref="ComingDepositsRecord"/> says, and lies there as rubble.
/// </summary>
public sealed record CeilingRecord
{
    /// <summary>The kind of cover that is ground under a ceiling that holds.</summary>
    public required DefinitionId Kind { get; init; }

    /// <summary>How far from its edge every finished building holds it that says nothing else itself, in metres, and how far an HQ does.</summary>
    public float BuildingReach { get; init; }
    public float HqReach { get; init; }

    /// <summary>A Storm brings down one piece for every so many cells that nothing holds, and at most so many pieces.</summary>
    public int CellsPerFall { get; init; }
    public int MostFalls { get; init; }
}
