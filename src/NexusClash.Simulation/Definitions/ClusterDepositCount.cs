namespace NexusClash.Simulation.Definitions;

/// <summary>How many Deposits a Cluster of one Good holds, at least and at most.</summary>
public readonly record struct ClusterDepositCount(DefinitionId Good, int Min, int Max);
