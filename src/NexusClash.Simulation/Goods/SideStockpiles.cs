using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// The first <see cref="ILogistics"/>: one Stockpile per Side, shared by all its buildings, so the
/// <see cref="GoodsContext"/> is ignored. It holds the Goods the match defines, in their authored
/// order; naming any other Good throws. Raises no events: views poll <see cref="Available(SideId, GoodsContext)"/>.
/// </summary>
public sealed class SideStockpiles : ILogistics
{
    private readonly SideId[] _sides;
    private readonly DefinitionId[] _goods;
    private readonly int[][] _counts;

    /// <summary>A Stockpile of <paramref name="goods"/> for each of <paramref name="sides"/>, in Seat order, holding the Goods at its place in <paramref name="starting"/>.</summary>
    public SideStockpiles(IReadOnlyList<SideId> sides, IReadOnlyList<GoodRecord> goods, IReadOnlyList<GoodAmounts> starting)
    {
        ArgumentNullException.ThrowIfNull(sides);
        ArgumentNullException.ThrowIfNull(goods);
        ArgumentNullException.ThrowIfNull(starting);
        _sides = [.. sides];
        _goods = new DefinitionId[goods.Count];
        for (int i = 0; i < _goods.Length; i++)
        {
            _goods[i] = goods[i].Id;
        }

        _counts = new int[_sides.Length][];
        for (int i = 0; i < _sides.Length; i++)
        {
            _counts[i] = new int[_goods.Length];
            Write(_counts[i], starting[i]);
        }
    }

    public GoodAmounts Available(SideId side, GoodsContext context)
    {
        int[] counts = CountsOf(side);
        var amounts = new GoodAmount[_goods.Length];
        for (int i = 0; i < amounts.Length; i++)
        {
            amounts[i] = new GoodAmount(_goods[i], counts[i]);
        }

        return [.. amounts];
    }

    public int Available(SideId side, GoodsContext context, DefinitionId good) => CountsOf(side)[IndexOf(good)];

    public bool CanAfford(SideId side, GoodsContext context, GoodAmounts cost)
    {
        int[] counts = CountsOf(side);
        foreach (GoodAmount amount in cost)
        {
            if (counts[IndexOf(amount.Good)] < amount.Amount)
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
        foreach (GoodAmount amount in cost)
        {
            counts[IndexOf(amount.Good)] -= amount.Amount;
        }

        return true;
    }

    public bool TryCharge(SideId side, GoodsContext context, DefinitionId good, int amount)
    {
        ref int count = ref CountsOf(side)[IndexOf(good)];
        if (count < amount)
        {
            return false;
        }

        count -= amount;
        return true;
    }

    public void Deposit(SideId side, GoodsContext context, GoodAmounts amounts)
    {
        foreach (GoodAmount amount in amounts)
        {
            Deposit(side, context, amount.Good, amount.Amount);
        }
    }

    public void Deposit(SideId side, GoodsContext context, DefinitionId good, int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        CountsOf(side)[IndexOf(good)] += amount;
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

    /// <summary>Visits every Side's Goods, Sides in Seat order and Goods in their authored order.</summary>
    internal void Walk(IStateWalker walker)
    {
        foreach (int[] counts in _counts)
        {
            for (int good = 0; good < counts.Length; good++)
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

    private int IndexOf(DefinitionId good)
    {
        for (int i = 0; i < _goods.Length; i++)
        {
            if (_goods[i] == good)
            {
                return i;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(good), good, "The match has no such Good.");
    }

    private void Write(int[] counts, GoodAmounts amounts)
    {
        Array.Clear(counts);
        foreach (GoodAmount amount in amounts)
        {
            counts[IndexOf(amount.Good)] = SimMath.Max(0, amount.Amount);
        }
    }
}
