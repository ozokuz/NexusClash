using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Economy;

/// <summary>Goods a Side has borrowed from the Exchange. It owes the same number of the same Good, whatever they cost by then, and gets its <paramref name="Deposit"/> back for them.</summary>
/// <param name="Deposit">What the Goods cost when they were borrowed, which the Side paid.</param>
/// <param name="DueAt">The tick in which the match takes them back by itself.</param>
public sealed record Loan(DefinitionId Good, int Amount, Credits Deposit, long DueAt);
