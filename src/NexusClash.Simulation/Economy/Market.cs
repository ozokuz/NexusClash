using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>
/// The one Market of a match: the Exchange's Shelf of every Good that has a price, in the Goods' authored order. It says what a
/// trade costs and moves the Shelf; who pays, and whether they can, is up to the match.
/// </summary>
public sealed class Market
{
    private const long PerMille = 1000;

    private readonly EconomyRecord _economy;
    private readonly GoodRecord[] _goods;
    private readonly int[] _shelves;

    /// <summary>How far each Shelf is on its way to drift by one piece, towards more above 0 and towards less below, in thousandths of a piece times the ticks between two settlements.</summary>
    private readonly long[] _drift;

    internal Market(EconomyRecord economy, ValueList<GoodRecord> goods)
    {
        _economy = economy;
        List<GoodRecord> traded = [];
        foreach (GoodRecord good in goods)
        {
            if (good.IsOnMarket)
            {
                traded.Add(good);
            }
        }

        _goods = [.. traded];
        _shelves = Array.ConvertAll(_goods, good => good.NormalShelf);
        _drift = new long[_goods.Length];
    }

    /// <summary>The Goods on the Market, in their authored order.</summary>
    public IReadOnlyList<GoodRecord> Goods => _goods;

    public bool Trades(DefinitionId good) => IndexOf(good) >= 0;

    /// <summary>How many of <paramref name="good"/> the Exchange has.</summary>
    public int ShelfOf(DefinitionId good) => _shelves[Known(good)];

    /// <summary>The price of the next <paramref name="good"/> bought.</summary>
    public Credits PriceOf(DefinitionId good) => MarketPrices.PriceAt(_goods[Known(good)], ShelfOf(good));

    /// <summary>What buying <paramref name="amount"/> of <paramref name="good"/> costs now, more than there are included.</summary>
    public Credits CostOf(DefinitionId good, int amount) => MarketPrices.CostOf(_goods[Known(good)], ShelfOf(good), amount);

    /// <summary>What selling <paramref name="amount"/> of <paramref name="good"/> brings now, without the Exchange's fee.</summary>
    public Credits EarnedBy(DefinitionId good, int amount) => MarketPrices.EarnedBy(_goods[Known(good)], ShelfOf(good), amount, _economy.SaleFeePerMille);

    /// <summary>
    /// Takes <paramref name="amount"/> of <paramref name="good"/> off its Shelf and returns what they cost. What the Shelf lacks comes from
    /// outside at the price of the last piece, so the Shelf never falls below empty; whoever may not have that checks <see cref="ShelfOf"/> first.
    /// </summary>
    internal Credits Take(DefinitionId good, int amount)
    {
        Credits cost = CostOf(good, amount);
        _shelves[Known(good)] -= SimMath.Min(ShelfOf(good), amount);
        return cost;
    }

    /// <summary>Puts <paramref name="amount"/> of <paramref name="good"/> on its Shelf and returns what they bring.</summary>
    internal Credits Put(DefinitionId good, int amount)
    {
        Credits earned = EarnedBy(good, amount);
        _shelves[Known(good)] += amount;
        return earned;
    }

    /// <summary>One tick of every Shelf's way back to normal: a share of the gap between two settlements, piece by piece.</summary>
    internal void Drift(int ticksPerSettlement)
    {
        long piece = PerMille * ticksPerSettlement;
        for (int i = 0; i < _goods.Length; i++)
        {
            long gap = _goods[i].NormalShelf - _shelves[i];
            _drift[i] += gap * _economy.ShelfDriftPerMille;
            int pieces = (int)(_drift[i] / piece);
            _drift[i] -= pieces * piece;
            _shelves[i] += pieces;
        }
    }

    internal void Walk(IStateWalker walker)
    {
        for (int i = 0; i < _goods.Length; i++)
        {
            walker.Walk(ref _shelves[i]);
            walker.Walk(ref _drift[i]);
        }
    }

    private int Known(DefinitionId good)
    {
        int index = IndexOf(good);
        return index >= 0 ? index : throw new ArgumentOutOfRangeException(nameof(good), good, "The Good is not on the Market.");
    }

    private int IndexOf(DefinitionId good) => Array.FindIndex(_goods, traded => traded.Id == good);
}
