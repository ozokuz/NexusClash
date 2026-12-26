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
/// What the match remembers of trades in a mode with cards: the Goods on their way to a Shelf, and of each Good the pieces that Sides didn't make themselves (<see cref="BoughtGoods"/>). Those are the last
/// a Side uses and the first it sells, so that none can buy a Good to make it dear and sell its own at that price while <see cref="DelaySales"/> works for it.
/// </summary>
internal sealed class SalesLedger
{
    private readonly GoodRecord[] _goods;
    private readonly BoughtGoods[] _bought;
    private readonly List<LateSale> _late = [];

    internal SalesLedger(Market market)
    {
        _goods = [.. market.Goods];
        _bought = Array.ConvertAll(_goods, _ => new BoughtGoods());
    }

    public List<LateSale> Late => _late;

    /// <summary>The pieces of <paramref name="good"/> that somebody didn't make; null for a Good that isn't on the Market.</summary>
    public BoughtGoods? Of(DefinitionId good) => Array.FindIndex(_goods, each => each.Id == good) is int index and >= 0 ? _bought[index] : null;

    /// <summary>Forgets what is in <paramref name="building"/>, which is gone.</summary>
    public void ForgetBuilt(EntityId building)
    {
        foreach (BoughtGoods bought in _bought)
        {
            bought.ForgetBuilt(building);
        }
    }

    public void Walk(IStateWalker walker)
    {
        foreach (BoughtGoods bought in _bought)
        {
            bought.Walk(walker);
        }
    }
}
