namespace NexusClash.Simulation.Definitions;

/// <summary>How many of one Robot a Side opens with.</summary>
public readonly record struct OpeningRobots(DefinitionId Robot, int Count);
