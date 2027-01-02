using System;
using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Views;

/// <summary>Ground that opens and closes by a clock (<see cref="TimedGroundRecord"/>), as everybody knows it: what is closed now, and what comes next, the Storms of the Weather included.</summary>
/// <param name="Closed">The marks that are closed now, as a mask (<see cref="MapGeneration.MapTerrain.IsClosed"/>).</param>
/// <param name="Ahead">The next changes in order.</param>
public sealed record GroundView(int Closed, ValueList<GroundChangeView> Ahead)
{
    /// <summary>The islands that can fall, in the order of their marks; empty where there are none.</summary>
    public ValueList<IslandView> Islands { get; init; } = [];

    /// <summary>The marks of the islands that take no new buildings, as a mask.</summary>
    public int Leaning
    {
        get
        {
            int marks = 0;
            foreach (IslandView island in Islands)
            {
                marks |= island.Leans ? 1 << (island.Mark - 1) : 0;
            }

            return marks;
        }
    }

    /// <summary>The marks of the islands that nothing holds any more or that are gone, as a mask.</summary>
    public int Falling
    {
        get
        {
            int marks = 0;
            foreach (IslandView island in Islands)
            {
                marks |= island.Falls ? 1 << (island.Mark - 1) : 0;
            }

            return marks;
        }
    }

    /// <summary>The gates of its channels (<see cref="GroundGatesRecord"/>); empty where there are none.</summary>
    public ValueList<GroundGateView> Gates { get; init; } = [];

    /// <summary>The channels that fill right now (<see cref="BurnRecord.FlowSeconds"/>). One that is closed and not among them is full.</summary>
    public ValueList<GroundFlowView> Flows { get; init; } = [];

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

/// <summary>The channel with <paramref name="Mark"/> is full as far as <paramref name="Share"/>, which <see cref="MapGeneration.ChannelFlow.ShareAt"/> counts.</summary>
public readonly record struct GroundFlowView(int Mark, float Share);

/// <summary>In <paramref name="InSeconds"/> exactly the marks in <paramref name="Closed"/> are closed.</summary>
/// <param name="IsStorm">True when a Storm does that, or its Omen, and not the clock of the ground.</param>
public readonly record struct GroundChangeView(float InSeconds, int Closed, bool IsStorm);

/// <summary>An island that can fall (<see cref="KeelRecord"/>), as everybody sees it.</summary>
/// <param name="Mark">The mark of its ground.</param>
/// <param name="Center">Its middle.</param>
/// <param name="Percent">How much is left of what holds it up.</param>
/// <param name="Leans">True when it takes no new buildings.</param>
/// <param name="Falls">True when nothing holds it any more; once its ground is closed it is gone.</param>
public readonly record struct IslandView(int Mark, System.Numerics.Vector3 Center, int Percent, bool Leans, bool Falls);
