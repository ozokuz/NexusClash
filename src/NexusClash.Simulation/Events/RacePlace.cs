using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Events;

/// <summary>Where a race goes: the <paramref name="Ground"/> itself, and how near its edge a Unit counts as there, in metres.</summary>
public readonly record struct RacePlace(NavFootprint Ground, float Reach);
