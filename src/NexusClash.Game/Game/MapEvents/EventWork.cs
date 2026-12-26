using NexusClash.Simulation.Definitions;

namespace NexusClash.MapEvents;

/// <summary>What the selected Workers can be sent to do at an open Map event: by a button of its board or a right-click on its place.</summary>
public abstract record EventWork;

/// <summary>Bring <paramref name="Good"/> from the Stockpile, trip after trip.</summary>
public sealed record BringWork(DefinitionId Good) : EventWork;

/// <summary>Go to <paramref name="Spot"/> of the contest and stay.</summary>
/// <param name="Does">What one does there, as in "hold this stake".</param>
public sealed record AttendWork(int Spot, string Does) : EventWork;
