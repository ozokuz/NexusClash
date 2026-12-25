using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>
/// The last prices of every Good on the Market, one for each <see cref="EconomyRecord.PriceSampleSeconds"/>. It is part of the match, so
/// a Guest who joins late and a Replay that jumps have the same history as everyone else.
/// </summary>
public sealed class PriceHistory
{
    private readonly int _ticksPerSample;
    private readonly int _most;
    private readonly DefinitionId[] _goods;
    private readonly List<Credits>[] _prices;

    /// <summary>What <see cref="Of"/> gives, made anew only when a price is added, as views ask for it every tick.</summary>
    private readonly ValueList<Credits>?[] _shown;

    internal PriceHistory(EconomyRecord economy, Market market)
    {
        _ticksPerSample = economy.PriceSampleSeconds * TickRate.TicksPerSecond;
        _most = economy.PriceSamples;
        _goods = [.. market.Goods.Select(good => good.Id)];
        _prices = Array.ConvertAll(_goods, good => new List<Credits> { market.PriceOf(good) });
        _shown = new ValueList<Credits>?[_goods.Length];
    }

    /// <summary>The past prices of <paramref name="good"/>, oldest first.</summary>
    public ValueList<Credits> Of(DefinitionId good)
    {
        int index = Array.IndexOf(_goods, good);
        return _shown[index] ??= [.. _prices[index]];
    }

    /// <summary>Remembers the prices when <paramref name="ticks"/> ticks have made another sample's time full.</summary>
    internal void Tick(long ticks, Market market)
    {
        if (ticks % _ticksPerSample != 0)
        {
            return;
        }

        for (int i = 0; i < _goods.Length; i++)
        {
            if (_prices[i].Count == _most)
            {
                _prices[i].RemoveAt(0);
            }

            _prices[i].Add(market.PriceOf(_goods[i]));
            _shown[i] = null;
        }
    }

    internal void Walk(IStateWalker walker)
    {
        for (int i = 0; i < _goods.Length; i++)
        {
            List<Credits> prices = _prices[i];
            int count = prices.Count;
            walker.Walk(ref count);
            if (walker.IsReading)
            {
                prices.Clear();
                _shown[i] = null;
            }

            for (int j = 0; j < count; j++)
            {
                long hundredths = walker.IsReading ? 0 : prices[j].Hundredths;
                walker.Walk(ref hundredths);
                if (walker.IsReading)
                {
                    prices.Add(new Credits(hundredths));
                }
            }
        }
    }
}
