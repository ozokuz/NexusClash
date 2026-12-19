using System;

namespace NexusClash.Simulation;

/// <summary>
/// The one place gameplay maths goes through. Simulation code calls these instead of
/// <see cref="Math"/> or <see cref="MathF"/> directly, so a platform-dependent function can be
/// swapped for a deterministic one here if results ever drift between machines. Add functions as
/// simulation code needs them.
/// </summary>
public static class SimMath
{
    /// <summary>The largest integer less than or equal to <paramref name="value"/>.</summary>
    public static double Floor(double value) => Math.Floor(value);

    /// <summary>The larger of two values.</summary>
    public static double Max(double first, double second) => Math.Max(first, second);
}
