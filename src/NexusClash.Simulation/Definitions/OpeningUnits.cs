namespace NexusClash.Simulation.Definitions;

/// <summary>How many of one Unit a Side opens with.</summary>
public readonly record struct OpeningUnits(DefinitionId Unit, int Count);
