namespace NexusClash.Simulation.Definitions;

/// <summary>An amount of one Good, named by its definition id.</summary>
public readonly record struct GoodAmount(DefinitionId Good, int Amount);
