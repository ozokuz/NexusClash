using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>How many Clusters of one Raw resource a Map has, Starter Clusters included.</summary>
public readonly record struct ClusterCount(DefinitionId Good, int Count);
