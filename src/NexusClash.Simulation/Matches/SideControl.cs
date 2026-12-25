using System.Collections.Generic;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Which Seats give Orders for which Sides (ADR 0023). A Seat goes by the Side it started with, and starts with that one alone, but one Seat may have
/// several Sides and one Side several Seats, or none. It says nothing about why: whoever changes it knows. The match asks it before every Order.
/// </summary>
public sealed class SideControl
{
    private readonly IReadOnlyList<SideId> _sides;

    /// <summary>For each Seat, a bit for each Side it gives Orders for.</summary>
    private readonly int[] _sidesOf;

    internal SideControl(IReadOnlyList<SideId> sides)
    {
        _sides = sides;
        _sidesOf = new int[sides.Count];
        foreach (SideId side in sides)
        {
            Give(side, side);
        }
    }

    /// <summary>True when the Seat of <paramref name="seat"/> may give Orders for <paramref name="side"/>.</summary>
    public bool MayOrder(SideId seat, SideId side) => (int)seat < _sidesOf.Length && (_sidesOf[(int)seat] & BitOf(side)) != 0;

    /// <summary>The Sides the Seat of <paramref name="seat"/> gives Orders for, in Seat order.</summary>
    public IReadOnlyList<SideId> SidesOf(SideId seat)
    {
        List<SideId> sides = new();
        foreach (SideId side in _sides)
        {
            if (MayOrder(seat, side))
            {
                sides.Add(side);
            }
        }

        return sides;
    }

    internal void Give(SideId seat, SideId side) => _sidesOf[(int)seat] |= BitOf(side);

    internal void Take(SideId seat, SideId side) => _sidesOf[(int)seat] &= ~BitOf(side);

    /// <summary>Has exactly those Seats give Orders for <paramref name="side"/> that give them for <paramref name="other"/>.</summary>
    internal void PassTo(SideId side, SideId other)
    {
        foreach (SideId seat in _sides)
        {
            if (MayOrder(seat, other))
            {
                Give(seat, side);
            }
            else
            {
                Take(seat, side);
            }
        }
    }

    internal void Walk(IStateWalker walker)
    {
        for (int i = 0; i < _sidesOf.Length; i++)
        {
            walker.Walk(ref _sidesOf[i]);
        }
    }

    private static int BitOf(SideId side) => 1 << (int)side;
}
