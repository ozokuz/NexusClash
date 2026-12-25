using System;
using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>
/// Who holds each of the <see cref="Total"/> Shares of one Side, and how long each buyer has to wait for the next. Everybody may know all of it.
/// A Share only ever passes from one holder to the next (<see cref="TryPass"/>), so there are always as many.
/// </summary>
public sealed class SideShares
{
    /// <summary>How many Shares a Side is split into.</summary>
    public const int Total = 10;

    /// <summary>The holder of each Share, null for an open one.</summary>
    private readonly SideId?[] _holders = new SideId?[Total];

    /// <summary>For each Side in Seat order, the first tick it may buy another of these in.</summary>
    private readonly long[] _nextPurchase;

    internal SideShares(SideId side, int own, int sides)
    {
        Side = side;
        _nextPurchase = new long[sides];
        Array.Fill(_holders, side, 0, own);
    }

    /// <summary>The Side these are Shares of.</summary>
    public SideId Side { get; }

    /// <summary>The holder of each Share, null for an open one, in no order that means anything.</summary>
    public IReadOnlyList<SideId?> Holders => _holders;

    /// <summary>How many are open.</summary>
    public int Open => HeldBy(null);

    /// <summary>How many <paramref name="holder"/> has; null asks for the open ones.</summary>
    public int HeldBy(SideId? holder)
    {
        int count = 0;
        foreach (SideId? each in _holders)
        {
            count += each == holder ? 1 : 0;
        }

        return count;
    }

    /// <summary>Passes one Share from <paramref name="from"/> to <paramref name="to"/>, null for open; false when <paramref name="from"/> has none.</summary>
    internal bool TryPass(SideId? from, SideId? to)
    {
        int index = Array.IndexOf(_holders, from);
        if (index < 0)
        {
            return false;
        }

        _holders[index] = to;
        return true;
    }

    /// <summary>The first tick in which the Side in seat <paramref name="seat"/> may buy another.</summary>
    internal long NextPurchaseOf(int seat) => _nextPurchase[seat];

    internal void HoldBack(int seat, long untilTick) => _nextPurchase[seat] = untilTick;

    internal void Walk(IStateWalker walker)
    {
        const int Nobody = -1;
        for (int i = 0; i < _holders.Length; i++)
        {
            int holder = (int?)_holders[i] ?? Nobody;
            walker.Walk(ref holder);
            _holders[i] = holder == Nobody ? null : (SideId)holder;
        }

        for (int i = 0; i < _nextPurchase.Length; i++)
        {
            walker.Walk(ref _nextPurchase[i]);
        }
    }
}
