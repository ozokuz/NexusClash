using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>The border <paramref name="Side"/> has marked, which everybody knows, seen or not.</summary>
/// <param name="Stretches">Its straight pieces, from one stone to the next.</param>
/// <param name="IsCrossed">True while its Side was warned of somebody lately; only its own Team learns that.</param>
public sealed record BorderView(SideId Side, ValueList<BorderStretch> Stretches, bool IsCrossed);
