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

    /// <summary>What is on each Shelf, and what is lent from it: the price goes by both, so that a loan moves no price.</summary>
    private readonly int[] _shelves;

    /// <summary>How many of each Good are lent, which nobody can buy.</summary>
    private readonly int[] _lent;

    /// <summary>How many more pieces than there are the price of each Good goes by, below 0 for fewer, which then aren't for sale. It follows from the cards in play and is no state of its own.</summary>
    private readonly int[] _imagined;

    /// <summary>The Shelf the price of each Good is held at, whatever is there; null for none. It follows from the cards in play.</summary>
    private readonly int?[] _held;

    /// <summary>How far each Shelf is on its way to drift by one piece, towards more above 0 and towards less below, in thousandths of a piece times the ticks between two settlements.</summary>
    private readonly long[] _drift;

    internal Market(EconomyRecord economy, ValueList<GoodRecord> goods, ValueList<OpeningShelf>? opening = null)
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
        foreach (OpeningShelf shelf in opening ?? [])
        {
            if (Array.FindIndex(_goods, good => good.Id == shelf.Good) is >= 0 and int index)
            {
                _shelves[index] = _goods[index].NormalShelf * shelf.Percent / 100;
            }
        }

        _lent = new int[_goods.Length];
        _imagined = new int[_goods.Length];
        _held = new int?[_goods.Length];
        _drift = new long[_goods.Length];
    }

    /// <summary>The Goods on the Market, in their authored order.</summary>
    public IReadOnlyList<GoodRecord> Goods => _goods;

    public bool Trades(DefinitionId good) => IndexOf(good) >= 0;

    /// <summary>How many of <paramref name="good"/> the Exchange has to sell.</summary>
    public int ShelfOf(DefinitionId good) => SimMath.Max(0, _shelves[Known(good)] + SimMath.Min(0, _imagined[Known(good)]) - _lent[Known(good)]);

    /// <summary>How many of <paramref name="good"/> its price goes by: those on the Shelf, those lent from it and those a card makes everybody believe in, or as many as there were when a card froze it.</summary>
    public int PricedShelfOf(DefinitionId good) => _held[Known(good)] ?? SimMath.Max(0, _shelves[Known(good)] + _imagined[Known(good)]);

    /// <summary>How many of <paramref name="good"/> its price would go by without cards.</summary>
    public int PlainShelfOf(DefinitionId good) => _shelves[Known(good)];

    /// <summary>True while a card moves the price of <paramref name="good"/>.</summary>
    public bool IsMoved(DefinitionId good) => _imagined[Known(good)] != 0;

    /// <summary>How many of <paramref name="good"/> there are that a card keeps from sale.</summary>
    public int HiddenOf(DefinitionId good) => SimMath.Max(0, -_imagined[Known(good)]);

    /// <summary>The price of the next <paramref name="good"/> bought.</summary>
    public Credits PriceOf(DefinitionId good) => MarketPrices.PriceAt(_goods[Known(good)], PricedShelfOf(good));

    /// <summary>What buying <paramref name="amount"/> of <paramref name="good"/> costs now, more than there are included.</summary>
    public Credits CostOf(DefinitionId good, int amount) => MarketPrices.CostOf(_goods[Known(good)], PricedShelfOf(good), amount);

    /// <summary>What selling <paramref name="amount"/> of <paramref name="good"/> brings now, without the Exchange's fee.</summary>
    public Credits EarnedBy(DefinitionId good, int amount) => MarketPrices.EarnedBy(_goods[Known(good)], PricedShelfOf(good), amount, _economy.SaleFeePerMille);

    /// <summary>
    /// Takes <paramref name="amount"/> of <paramref name="good"/> off its Shelf and returns what they cost. What the Shelf lacks comes from
    /// outside, so the Shelf never falls below empty; whoever may not have that checks <see cref="ShelfOf"/> first.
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

    /// <summary>Lends <paramref name="amount"/> of <paramref name="good"/>: they leave the Shelf, but the price stays as it is.</summary>
    internal void Lend(DefinitionId good, int amount) => _lent[Known(good)] += amount;

    /// <summary>Ends the loan of <paramref name="amount"/> of <paramref name="good"/>, which are back on the Shelf, brought or bought for the deposit.</summary>
    internal void TakeBack(DefinitionId good, int amount) => _lent[Known(good)] -= amount;

    /// <summary>Has the price of <paramref name="good"/> go by <paramref name="pieces"/> more than there are.</summary>
    internal void Imagine(DefinitionId good, int pieces) => _imagined[Known(good)] = pieces;

    /// <summary>Has the price of <paramref name="good"/> stay as it is with <paramref name="pieces"/> on its Shelf; null lets it go.</summary>
    internal void Hold(DefinitionId good, int? pieces) => _held[Known(good)] = pieces;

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
            walker.Walk(ref _lent[i]);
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
