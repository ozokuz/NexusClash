using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>Goods that were sold and are on their way to their Shelf, where nobody can buy them yet and no price goes by them.</summary>
/// <param name="LandsAt">The tick in which they get there.</param>
public readonly record struct LateSale(DefinitionId Good, int Amount, long LandsAt)
{
    internal static LateSale Walk(IStateWalker walker, LateSale sale)
    {
        DefinitionId good = sale.Good;
        int amount = sale.Amount;
        long landsAt = sale.LandsAt;
        walker.Walk(ref good);
        walker.Walk(ref amount);
        walker.Walk(ref landsAt);
        return new LateSale(good, amount, landsAt);
    }
}

/// <summary>
/// What a card that delays sales needs to know: the Goods on their way to a Shelf, and of each Side's Goods how many it didn't make itself. Those are the last it uses and the first it sells,
/// so that no Side can buy a Good to make it dear and sell its own at that price.
/// </summary>
internal sealed class SalesLedger
{
    private readonly GoodRecord[] _goods;
    private readonly SideId[] _sides;

    /// <summary>For each Side in Seat order, for each Good on the Market in its order.</summary>
    private readonly int[] _bought;
    private readonly List<LateSale> _late = [];

    internal SalesLedger(IReadOnlyList<SideId> sides, Market market)
    {
        _sides = [.. sides];
        _goods = [.. market.Goods];
        _bought = new int[_sides.Length * _goods.Length];
    }

    public List<LateSale> Late => _late;

    /// <summary>How many of the <paramref name="stock"/> pieces of <paramref name="good"/> that <paramref name="side"/> has it didn't make.</summary>
    public int BoughtOf(SideId side, DefinitionId good, int stock) => IndexOf(side, good) is int index and >= 0 ? SimMath.Min(_bought[index], stock) : 0;

    /// <summary>Counts <paramref name="amount"/> more, below 0 for fewer, of which it had <paramref name="stock"/> before.</summary>
    public void Note(SideId side, DefinitionId good, int stock, int amount)
    {
        if (IndexOf(side, good) is int index and >= 0)
        {
            _bought[index] = SimMath.Max(0, SimMath.Min(_bought[index], stock) + amount);
        }
    }

    public void Walk(IStateWalker walker)
    {
        for (int i = 0; i < _bought.Length; i++)
        {
            walker.Walk(ref _bought[i]);
        }
    }

    private int IndexOf(SideId side, DefinitionId good)
    {
        int index = Array.FindIndex(_goods, each => each.Id == good);
        return index < 0 ? -1 : (Array.IndexOf(_sides, side) * _goods.Length) + index;
    }
}
