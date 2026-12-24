namespace NexusClash.Simulation.Definitions;

/// <summary>The people a building brings: one new <paramref name="Unit"/> next to it for free every <paramref name="Seconds"/>, while its Side is below its Unit cap.</summary>
public sealed record ArrivalRecord(DefinitionId Unit, float Seconds);
