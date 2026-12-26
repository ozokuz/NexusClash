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

/// <summary>What a Bot in business keeps because it will be dearer, whether a rumour, a shock or a false price made it buy.</summary>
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

    /// <summary>How many of the Good at <paramref name="good"/> it would buy for up to <paramref name="credits"/>: never so many that the Shelf runs low, nor more than there is room and Credits for.</summary>
    public static int LotOf(IDesk desk, int good, double credits)
    {
        credits = SimMath.Min(credits, desk.Cash - desk.PutAside);
        int amount = SimMath.Min(desk.ShelfOf(good) / SimMath.Max(1, desk.Rules.RumourShelfOneIn), desk.RoomFor(good));
        while (amount > 0 && desk.CostOf(good, amount) > credits)
        {
            amount--;
        }

        return amount;
    }

    /// <summary>Buys as much of the Good at <paramref name="good"/> as the Bot puts into something like this, to sell it between <paramref name="from"/> and <paramref name="until"/>.</summary>
    public void Buy(IDesk desk, int good, double from, double until)
    {
        int amount = LotOf(desk, good, desk.Character.ShockCredits - Spent);
        double cost = desk.CostOf(good, amount);
        if (amount > 0 && desk.Does(MatchOrder.BuyGood(desk.Seat, desk.GoodAt(good).Id, amount)))
        {
            Add(new StashLot(good, amount, cost, from, until));
        }
    }
}
