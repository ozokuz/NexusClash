using System;
using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// The first <see cref="ILogistics"/>: one Stockpile per Side, shared by all its buildings, so the
/// <see cref="GoodsContext"/> is ignored. Raises no events: views poll <see cref="Available"/>.
/// </summary>
public sealed class SideStockpiles : ILogistics
{
    private const int GoodCount = 5;

    private readonly SideId[] _sides;
    private readonly int[][] _counts;

    /// <summary>A Stockpile holding <paramref name="starting"/> for each of <paramref name="sides"/>, in Seat order.</summary>
    public SideStockpiles(IReadOnlyList<SideId> sides, GoodAmounts starting)
    {
        ArgumentNullException.ThrowIfNull(sides);
        _sides = [.. sides];
        _counts = new int[_sides.Length][];
        for (int i = 0; i < _sides.Length; i++)
        {
            _counts[i] = new int[GoodCount];
            Write(_counts[i], starting);
        }
    }

    public GoodAmounts Available(SideId side, GoodsContext context)
    {
        int[] counts = CountsOf(side);
        return new GoodAmounts(counts[0], counts[1], counts[2], counts[3], counts[4]);
    }

    public bool CanAfford(SideId side, GoodsContext context, GoodAmounts cost)
    {
        int[] counts = CountsOf(side);
        for (int good = 0; good < GoodCount; good++)
        {
            if (counts[good] < cost.Get((GoodType)good))
            {
                return false;
            }
        }

        return true;
    }

    public bool TryCharge(SideId side, GoodsContext context, GoodAmounts cost)
    {
        if (!CanAfford(side, context, cost))
        {
            return false;
        }

        int[] counts = CountsOf(side);
        for (int good = 0; good < GoodCount; good++)
        {
            counts[good] -= cost.Get((GoodType)good);
        }

        return true;
    }

    public void Deposit(SideId side, GoodsContext context, GoodAmounts amounts)
    {
        for (int good = 0; good < GoodCount; good++)
        {
            Deposit(side, context, (GoodType)good, amounts.Get((GoodType)good));
        }
    }

    public void Deposit(SideId side, GoodsContext context, GoodType good, int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        CountsOf(side)[(int)good] += amount;
    }

    /// <summary>
    /// Sets <paramref name="side"/>'s Stockpile outright (negative amounts become zero). Only for a LAN
    /// Guest applying the Host's snapshot and for staging tests and screenshots; goes away when the
    /// Guest runs the simulation itself (#24).
    /// </summary>
    public void Overwrite(SideId side, GoodAmounts amounts)
    {
        Write(CountsOf(side), amounts);
    }

    /// <summary>Visits every Side's Goods, Sides in Seat order and Goods in <see cref="GoodType"/> order.</summary>
    internal void Walk(IStateWalker walker)
    {
        foreach (int[] counts in _counts)
        {
            for (int good = 0; good < GoodCount; good++)
            {
                walker.Walk(ref counts[good]);
            }
        }
    }

    private int[] CountsOf(SideId side)
    {
        int index = Array.IndexOf(_sides, side);
        return index >= 0
            ? _counts[index]
            : throw new ArgumentOutOfRangeException(nameof(side), side, "The match has no such Side.");
    }

    private static void Write(int[] counts, GoodAmounts amounts)
    {
        for (int good = 0; good < GoodCount; good++)
        {
            counts[good] = SimMath.Max(0, amounts.Get((GoodType)good));
        }
    }
}
