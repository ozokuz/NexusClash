using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// What a Bot expects of the Market: what it earns or pays a minute when it goes on selling or buying a Good at some pace. A Shelf drifts
/// back to normal while a pace pushes it away, so the more of one Good a Bot sells the less each brings, and what it buys gets dearer.
/// </summary>
internal sealed class MarketOutlook
{
    private readonly Dictionary<DefinitionId, int> _indexOf = [];
    private readonly double[] _shelf;
    private readonly double[] _rest;
    private readonly double[] _root;
    private readonly double[] _before;
    private readonly bool[] _isDoubted;
    private readonly bool[] _isTooCheap;
    private readonly double _kept;
    private readonly double _scarcity;
    private readonly double _fresh;
    private double _push;
    private double _stay;

    public MarketOutlook(Market market, EconomyRecord economy, BusinessBotRecord rules)
    {
        Market = market;
        for (int i = 0; i < market.Goods.Count; i++)
        {
            _indexOf.Add(market.Goods[i].Id, i);
        }

        _shelf = new double[market.Goods.Count];
        _rest = new double[market.Goods.Count];
        _root = new double[market.Goods.Count];
        _before = new double[market.Goods.Count];
        _isDoubted = new bool[market.Goods.Count];
        _isTooCheap = new bool[market.Goods.Count];
        for (int i = 0; i < _shelf.Length; i++)
        {
            _shelf[i] = market.Goods[i].NormalShelf;
            _root[i] = market.Goods[i].Price * SimMath.Sqrt((double)market.Goods[i].NormalShelf);
        }

        _scarcity = rules.ScarcityTimes;
        _fresh = rules.ShelfFreshnessPerMille / 1000d;
        _kept = 1d - (economy.SaleFeePerMille / 1000d);
        double drift = economy.ShelfDriftPerMille / 1000d * 60d / economy.SettlementSeconds;
        double gone = drift * rules.OutlookMinutes;
        // The mean over the time looked ahead of what is left of a gap, and of how far a steady pace has pushed the Shelf.
        _stay = gone > 0d ? (1d - SimMath.Exp(-gone)) / gone : 1d;
        _push = drift > 0d ? (1d - _stay) / drift : rules.OutlookMinutes / 2d;
    }

    public Market Market { get; }

    public int Count => _shelf.Length;

    /// <summary>The place of <paramref name="good"/> on the Market; -1 when it isn't traded.</summary>
    public int IndexOf(DefinitionId good) => _indexOf.GetValueOrDefault(good, -1);

    /// <summary>Looks at the Shelves again, letting what was there before fade over a few looks, so that one large trade doesn't turn a base around.</summary>
    public void Look()
    {
        for (int i = 0; i < _shelf.Length; i++)
        {
            if (_isDoubted[i])
            {
                continue;
            }

            GoodRecord good = Market.Goods[i];
            _shelf[i] += (Market.PricedShelfOf(good.Id) - _shelf[i]) * _fresh;
            _rest[i] = good.NormalShelf + ((_shelf[i] - good.NormalShelf) * _stay);
        }
    }

    /// <summary>Remembers what it thinks of the Shelf of the Good at <paramref name="index"/>, in case the next price it sees is a false one.</summary>
    public void Remember(int index) => _before[index] = _shelf[index];

    /// <summary>Goes by what it remembers of the Good at <paramref name="index"/> from now on, as its price won't last.</summary>
    /// <param name="isTooCheap">True when it costs less than it should, so that a Bot that can wait doesn't sell.</param>
    public void Doubt(int index, bool isTooCheap)
    {
        GoodRecord good = Market.Goods[index];
        _shelf[index] = _before[index];
        _rest[index] = good.NormalShelf + ((_shelf[index] - good.NormalShelf) * _stay);
        _isDoubted[index] = true;
        _isTooCheap[index] = isTooCheap;
    }

    /// <summary>Goes by the price of the Good at <paramref name="index"/> again.</summary>
    public void Trust(int index) => _isDoubted[index] = _isTooCheap[index] = false;

    /// <summary>The least a patient Bot takes for the Good at <paramref name="index"/> while that is cheaper than it will soon be; 0 at any other time.</summary>
    public double FloorOf(int index) => _isTooCheap[index] ? _root[index] / SimMath.Sqrt(SimMath.Max(1d, _before[index])) * _kept : 0d;

    /// <summary>What <paramref name="pace"/> pieces a minute of the Good at <paramref name="index"/> bring a minute; below zero for a pace below zero, which buys.</summary>
    public double ValueOf(int index, double pace)
    {
        if (pace == 0d)
        {
            return 0d;
        }

        double shelf = _rest[index] + (pace * _push);
        if (pace > 0d)
        {
            return pace * _root[index] / SimMath.Sqrt(SimMath.Max(1d, shelf)) * _kept;
        }

        return shelf >= 1d ? pace * _root[index] / SimMath.Sqrt(shelf) : pace * _root[index] * (1d + ((1d - shelf) * _scarcity));
    }

    /// <summary>What one more or less of the Good at <paramref name="index"/> is worth at <paramref name="pace"/>, in Credits.</summary>
    public double PriceAt(int index, double pace) =>
        _root[index] / SimMath.Sqrt(SimMath.Max(1d, _rest[index] + (pace * _push)));

    /// <summary>What <paramref name="amount"/> pieces bring when they are sold now.</summary>
    public double SaleOf(int index, int amount)
    {
        double shelf = Market.PricedShelfOf(Market.Goods[index].Id);
        return amount <= 0 ? 0d : 2d * _root[index] * (SimMath.Sqrt(shelf + amount) - SimMath.Sqrt(SimMath.Max(0d, shelf))) * _kept;
    }

    /// <summary>What <paramref name="amount"/> pieces cost now; infinite when the Shelf hasn't got as many.</summary>
    public double CostOf(int index, int amount)
    {
        double shelf = Market.PricedShelfOf(Market.Goods[index].Id);
        return amount <= 0 ? 0d : amount > Market.ShelfOf(Market.Goods[index].Id) ? double.PositiveInfinity
            : 2d * _root[index] * (SimMath.Sqrt(shelf + 1d) - SimMath.Sqrt(shelf - amount + 1d));
    }
}
