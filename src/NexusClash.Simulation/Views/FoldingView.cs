using NexusClash.Simulation.Buildings;

namespace NexusClash.Simulation.Views;

/// <summary>What everyone who sees a folded building sees: that it is folded and for how long still.</summary>
/// <param name="To">Where it is to open; null for all but its Team and spectators.</param>
public sealed record FoldingView(float SecondsLeft, BuildPlacement? To);
