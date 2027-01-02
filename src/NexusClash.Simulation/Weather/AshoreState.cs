using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Weather;

/// <summary>A Unit that left ground which closes soon, or was washed from it.</summary>
/// <param name="Work">What it did before, which it takes up again once there is time for it.</param>
internal sealed record AshoreState(InterruptedWork Work);
