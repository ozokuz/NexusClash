using System;
using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Views;

/// <summary>Ground that opens and closes by a clock (<see cref="TimedGroundRecord"/>), as everybody knows it: what is closed now, and what comes next, the Storms of the Weather included.</summary>
/// <param name="Closed">The marks that are closed now, as a mask (<see cref="MapGeneration.MapTerrain.IsClosed"/>).</param>
/// <param name="Ahead">The next changes in order.</param>
public sealed record GroundView(int Closed, ValueList<GroundChangeView> Ahead)
{
    /// <summary>The gates of its channels (<see cref="GroundGatesRecord"/>); empty where there are none.</summary>
    public ValueList<GroundGateView> Gates { get; init; } = [];

    /// <summary>In how many seconds anything that is open now closes; null when nothing does.</summary>
    public float? SecondsToClosing => FirstWhere(closed => (closed & ~Closed) != 0);

    /// <summary>In how many seconds anything that is closed now opens; null when nothing does.</summary>
    public float? SecondsToOpening => FirstWhere(closed => (Closed & ~closed) != 0);

    /// <summary>The marks that close next and are open now; 0 when none does.</summary>
    public int NextClosed
    {
        get
        {
            foreach (GroundChangeView change in Ahead)
            {
                if ((change.Closed & ~Closed) != 0)
                {
                    return change.Closed & ~Closed;
                }
            }

            return 0;
        }
    }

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

/// <summary>The gate at <paramref name="Place"/> of the channel with <paramref name="Mark"/>.</summary>
public readonly record struct GroundGateView(int Mark, Vector3 Place, bool IsShut);

/// <summary>In <paramref name="InSeconds"/> exactly the marks in <paramref name="Closed"/> are closed.</summary>
/// <param name="IsStorm">True when a Storm does that, or its Omen, and not the clock of the ground.</param>
public readonly record struct GroundChangeView(float InSeconds, int Closed, bool IsStorm);
