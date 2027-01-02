using System;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Views;

/// <summary>Ground that opens and closes by a clock (<see cref="TimedGroundRecord"/>), as everybody knows it: what is closed now, and what comes next, the Storms of the Weather included.</summary>
/// <param name="Closed">The marks that are closed now, as a mask (<see cref="MapGeneration.MapTerrain.IsClosed"/>).</param>
/// <param name="Ahead">The next changes in order.</param>
public sealed record GroundView(int Closed, ValueList<GroundChangeView> Ahead)
{
    /// <summary>In how many seconds anything that is open now closes; null when nothing does.</summary>
    public float? SecondsToClosing => FirstWhere(closed => (closed & ~Closed) != 0);

    /// <summary>In how many seconds anything that is closed now opens; null when nothing does.</summary>
    public float? SecondsToOpening => FirstWhere(closed => (Closed & ~closed) != 0);

    private float? FirstWhere(Func<int, bool> isIt)
    {
        foreach (GroundChangeView change in Ahead)
        {
            if (isIt(change.Closed))
            {
                return change.InSeconds;
            }
        }

        return null;
    }
}

/// <summary>In <paramref name="InSeconds"/> exactly the marks in <paramref name="Closed"/> are closed.</summary>
/// <param name="IsStorm">True when a Storm does that, or its Omen, and not the clock of the ground.</param>
public readonly record struct GroundChangeView(float InSeconds, int Closed, bool IsStorm);
