using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>Goods a Bot bought to sell them again.</summary>
/// <param name="Good">Their place on the Market.</param>
/// <param name="Paid">What they cost together.</param>
/// <param name="From">When it starts to look for a better price, in seconds of match time.</param>
/// <param name="Until">When it sells them for whatever they bring.</param>
internal readonly record struct StashLot(int Good, int Amount, double Paid, double From, double Until);

/// <summary>What a Bot in business keeps because a rumour says it will be dearer. A price that a Scheme or a shock moves is no reason to buy: what was bought brings no more than it cost then.</summary>
internal sealed class Stash
{
    private readonly List<StashLot> _lots = [];

    /// <summary>What all of it cost.</summary>
    public double Spent
    {
        get
        {
            double spent = 0d;
            foreach (StashLot lot in _lots)
            {
                spent += lot.Paid;
            }

            return spent;
        }
    }

    public void Add(StashLot lot) => _lots.Add(lot);

    /// <summary>Has the base at home keep what waits here.</summary>
    public void Reserve(BusinessWorld world)
    {
        foreach (StashLot lot in _lots)
        {
            world.Home.Keep(lot.Good, lot.Amount);
        }
    }

    /// <summary>Sells every lot that brings more than it cost by now, or for which the wait is over.</summary>
    public void Sell(BusinessWorld world)
    {
        for (int i = _lots.Count - 1; i >= 0; i--)
        {
            StashLot lot = _lots[i];
            DefinitionId id = world.Outlook.Market.Goods[lot.Good].Id;
            int amount = SimMath.Min(lot.Amount, world.Home.StockOf(lot.Good));
            if (amount <= 0 || (world.Seconds >= lot.From && world.Outlook.SaleOf(lot.Good, amount) > lot.Paid) || world.Seconds > lot.Until)
            {
                _lots.RemoveAt(i);
                if (amount > 0)
                {
                    world.Submit(MatchOrder.SellGood(world.Seat, id, amount));
                }
            }
        }
    }
}
