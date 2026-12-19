namespace NexusClash.Simulation;

/// <summary>
/// The fixed length of a simulation tick (ADR 0009). The simulation only counts ticks; these
/// constants say how much simulated time a tick stands for.
/// </summary>
public static class TickRate
{
    /// <summary>Simulation ticks per simulated second.</summary>
    public const int TicksPerSecond = 30;

    /// <summary>Simulated seconds one tick covers.</summary>
    public const float TickSeconds = 1f / TicksPerSecond;

    /// <summary>The simulated seconds that <paramref name="ticks"/> ticks cover.</summary>
    public static float SecondsOf(long ticks) => ticks * TickSeconds;
}
