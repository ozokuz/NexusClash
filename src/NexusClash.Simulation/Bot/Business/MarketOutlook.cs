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
    /// <summary>What a piece from an empty Shelf costs, in times its price there: nobody can count on getting one.</summary>
    private const double Scarcity = 4d;

    private readonly Dictionary<DefinitionId, int> _indexOf = [];
    private readonly double[] _shelf;
    private readonly double[] _rest;
    private readonly double[] _root;
    private readonly double _kept;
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
        for (int i = 0; i < _shelf.Length; i++)
        {
            _shelf[i] = market.Goods[i].NormalShelf;
            _root[i] = market.Goods[i].Price * SimMath.Sqrt((double)market.Goods[i].NormalShelf);
        }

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
        const double Fresh = 0.2d;
        for (int i = 0; i < _shelf.Length; i++)
        {
            GoodRecord good = Market.Goods[i];
            _shelf[i] += (Market.PricedShelfOf(good.Id) - _shelf[i]) * Fresh;
            _rest[i] = good.NormalShelf + ((_shelf[i] - good.NormalShelf) * _stay);
        }
    }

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

        return shelf >= 1d ? pace * _root[index] / SimMath.Sqrt(shelf) : pace * _root[index] * (1d + ((1d - shelf) * Scarcity));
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
