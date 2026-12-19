namespace NexusClash.Simulation;

/// <summary>
/// Turns frame time into whole fixed simulation ticks (ADR 0009). The match advances gameplay only
/// in these ticks, so how frame time is split into frames never changes the result. A long frame,
/// or a <see cref="Speed"/> above 1, runs several ticks in one frame. The game feeds it real time;
/// the simulation itself only ever counts ticks.
/// </summary>
public sealed class SimulationClock
{
    /// <summary>Simulation ticks per simulated second.</summary>
    public const int TicksPerSecond = 30;

    /// <summary>Simulated seconds one tick covers.</summary>
    public const float TickSeconds = 1f / TicksPerSecond;

    private const double ExactTickSeconds = 1.0 / TicksPerSecond;

    /// <summary>Most ticks one frame may run; time beyond it is dropped so a stall can't snowball.</summary>
    public const int MaxTicksPerFrame = 64;

    private double accumulatedSeconds;

    /// <summary>Simulated seconds per real second: 0 pauses, 1 is normal, 8 runs eight ticks per tick of time.</summary>
    public float Speed { get; set; } = 1f;

    /// <summary>How far drawing is into the next tick, from 0 (at the last tick) to just under 1.</summary>
    public float InterpolationFraction => (float)(accumulatedSeconds / ExactTickSeconds);

    /// <summary>The simulated seconds that <paramref name="ticks"/> ticks cover.</summary>
    public static float SecondsOf(long ticks) => ticks * TickSeconds;

    /// <summary>Adds one frame's time and returns how many ticks to run now.</summary>
    public int Advance(double frameSeconds)
    {
        if (frameSeconds <= 0.0 || Speed <= 0f)
        {
            return 0;
        }

        accumulatedSeconds += frameSeconds * Speed;
        // A small epsilon keeps 1/144 s frames from losing a tick to rounding.
        int ticks = (int)SimMath.Floor((accumulatedSeconds + 1e-9) / ExactTickSeconds);
        if (ticks <= 0)
        {
            return 0;
        }

        if (ticks > MaxTicksPerFrame)
        {
            accumulatedSeconds = 0.0;
            return MaxTicksPerFrame;
        }

        accumulatedSeconds = SimMath.Max(0.0, accumulatedSeconds - ticks * ExactTickSeconds);
        return ticks;
    }
}
