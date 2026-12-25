using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>The deals of a Bot in business: contracts from the board, races to Traders, and Goods it buys because of what the ticker says.</summary>
internal sealed class DealDirector
{
    private readonly WorkDirector _work;
    private readonly List<Rumour> _rumours = [];
    private long _heardUntil = -1;
    private double _nextPurchaseAt;

    public DealDirector(WorkDirector work) => _work = work;

    /// <summary>Goods bought on a rumour, what each cost and until when to wait for a better price.</summary>
    private readonly record struct Rumour(int Good, int Amount, double Paid, double Until);

    /// <summary>Has the bases keep what they have promised or are waiting to sell dearer.</summary>
    public void Reserve(BusinessWorld world)
    {
        if (world.Match.ContractOf(world.Seat) is Contract signed && world.Outlook.IndexOf(signed.Good) is >= 0 and int good)
        {
            world.Home.Keep(good, signed.Amount);
        }

        foreach (Rumour rumour in _rumours)
        {
            world.Home.Keep(rumour.Good, rumour.Amount);
        }

        if (world.Match.TraderKnownTo(world.Seat) is { Wants: true } trader && world.Outlook.IndexOf(trader.Good) is >= 0 and int wanted)
        {
            foreach (OwnBase home in world.Bases)
            {
                home.Keep(wanted, SimMath.Min(trader.Left, world.Character.MostRunners * world.Economy.Traders!.GoodsPerBill));
            }
        }
    }

    public void Tick(BusinessWorld world)
    {
        if (world.Match.ContractOf(world.Seat) is Contract signed)
        {
            KeepContract(world, signed);
        }
        else
        {
            Sign(world);
        }

        if (world.Match.TraderKnownTo(world.Seat) is TraderVisit visit)
        {
            foreach (OwnBase home in world.Bases)
            {
                Race(world, home, visit);
            }
        }

        Listen(world);
    }

    private static double SecondsTo(BusinessWorld world, long tick) => TickRate.SecondsOf(tick - world.Match.Tick);

    /// <summary>Signs the best contract that is worth it, if there is one.</summary>
    private void Sign(BusinessWorld world)
    {
        Contract? best = null;
        double most = 0d;
        foreach (Contract offer in world.Match.Contracts)
        {
            if (offer.Side != null || world.Outlook.IndexOf(offer.Good) is not (>= 0 and int good) || offer.Amount > world.Home.Room)
            {
                continue;
            }

            double pays = BusinessWorld.ToDouble(offer.Pays);
            double makes = SimMath.Max(0d, _work.Now.PaceOf(good)) * SecondsTo(world, offer.DueAt) / 60d * world.Character.ContractHopePerMille / 1000d;
            int own = SimMath.Min(offer.Amount, world.Home.StockOf(good) + (int)makes);
            double gain = pays - world.Outlook.SaleOf(good, own) - world.Outlook.CostOf(good, offer.Amount - own);
            double score = world.Character.SignsLargest ? pays : gain;
            if (gain >= pays * world.Character.ContractGainPerMille / 1000d && score > most)
            {
                (best, most) = (offer, score);
            }
        }

        if (best != null)
        {
            world.Submit(MatchOrder.SignContract(world.Seat, best.Id));
        }
    }

    /// <summary>Hands over what was promised once it is there, and buys what is missing: a little at a time while there is time.</summary>
    private void KeepContract(BusinessWorld world, Contract signed)
    {
        double lastSeconds = world.Rules.ContractLastSeconds;
        double pauseSeconds = world.Rules.ContractPauseSeconds;
        int good = world.Outlook.IndexOf(signed.Good);
        int missing = signed.Amount - world.Home.StockOf(good);
        double left = SecondsTo(world, signed.DueAt);
        if (missing > 0 && left < lastSeconds)
        {
            // The rest at any price that still beats the penalty.
            double cost = world.Outlook.CostOf(good, missing);
            if (cost < BusinessWorld.ToDouble(signed.Pays) + BusinessWorld.ToDouble(signed.Penalty))
            {
                world.Submit(MatchOrder.BuyGood(world.Seat, signed.Good, missing));
            }
        }
        else if (missing > 0 && world.Seconds >= _nextPurchaseAt)
        {
            _nextPurchaseAt = world.Seconds + pauseSeconds;
            double makes = SimMath.Max(0d, _work.Now.PaceOf(good)) * (left - lastSeconds) / 60d;
            int amount = (int)SimMath.Ceiling((missing - makes) * pauseSeconds / SimMath.Max(pauseSeconds, left - lastSeconds));
            if (amount > 0 && world.Outlook.Market.PriceOf(signed.Good) < signed.Each && world.Outlook.CostOf(good, amount) <= world.BasePurse)
            {
                world.Submit(MatchOrder.BuyGood(world.Seat, signed.Good, amount));
            }
        }

        if (world.Home.StockOf(good) >= signed.Amount)
        {
            world.Submit(MatchOrder.DeliverContract(world.Seat));
        }
    }

    /// <summary>Sends Workers of <paramref name="home"/> to the Trader when each of them brings more there than at home, so that they are there when it lands.</summary>
    private void Race(BusinessWorld world, OwnBase home, TraderVisit visit)
    {
        if (home.Hq == null || home.Workers.Count == 0 || world.Outlook.IndexOf(visit.Good) is not (>= 0 and int good))
        {
            return;
        }

        TradersRecord rules = world.Economy.Traders!;
        Vector3 place = world.Match.Landings[visit.Landing].Position;
        double seconds = home.FromHq(place) / home.WorkerSpeed;
        double lands = SecondsTo(world, visit.LandsAt);
        if (double.IsInfinity(seconds) || lands > seconds + world.Rules.RacePurchaseSeconds)
        {
            return;
        }

        double each = BusinessWorld.ToDouble(visit.Each);
        double price = BusinessWorld.ToDouble(world.Outlook.Market.PriceOf(visit.Good));
        int stock = home.StockOf(good);
        int most = visit.Wants ? stock + (each > price ? world.Outlook.Market.ShelfOf(visit.Good) / world.Rules.RaceShelfOneIn : 0) : home.Room - stock;
        double gain = (visit.Wants ? each - price : price - each) * rules.GoodsPerBill;
        double wage = _work.Now.Value / SimMath.Max(1, home.Workers.Count) * ((seconds * 2d) + (rules.BillSeconds * (double)world.Rules.RaceWaitBills)) / 60d;
        if (gain <= wage)
        {
            return;
        }

        int runners = SimMath.Min(SimMath.Min(world.Character.MostRunners, home.Workers.Count / world.Rules.RunnersOneIn), (SimMath.Min(visit.Left, most) + rules.GoodsPerBill - 1) / rules.GoodsPerBill);
        int missing = SimMath.Min(visit.Left, runners * rules.GoodsPerBill) - stock;
        if (visit.Wants && missing > 0 && world.Outlook.CostOf(good, missing) < SimMath.Min(world.BasePurse, missing * each * (world.Rules.RaceSpendPerMille / 1000d)))
        {
            world.Submit(MatchOrder.BuyGood(home.Side, visit.Good, missing));
        }

        if (lands > seconds + world.Rules.RaceEarlySeconds || SecondsTo(world, visit.LeavesAt) < seconds)
        {
            return;
        }

        for (int sent = world.Match.SentTo(visit.Id, home.Side); sent < runners; sent++)
        {
            if (_work.Nearest(world, home, place) is not UnitState runner || !world.Does(MatchOrder.JoinRace(home.Side, [runner.Id], visit.Id)))
            {
                return;
            }
        }
    }

    /// <summary>
    /// Buys a Good when the ticker says that somebody will soon need it, and sells it again once it is dearer or the wait is over.
    /// </summary>
    private void Listen(BusinessWorld world)
    {
        if (world.Character.RumourCredits <= 0 || world.Match.Ticker == null)
        {
            return;
        }

        for (int i = _rumours.Count - 1; i >= 0; i--)
        {
            Rumour rumour = _rumours[i];
            DefinitionId id = world.Outlook.Market.Goods[rumour.Good].Id;
            int amount = SimMath.Min(rumour.Amount, world.Home.StockOf(rumour.Good));
            if (amount <= 0 || world.Outlook.SaleOf(rumour.Good, amount) > rumour.Paid || world.Seconds > rumour.Until)
            {
                _rumours.RemoveAt(i);
                if (amount > 0)
                {
                    world.Submit(MatchOrder.SellGood(world.Seat, id, amount));
                }
            }
        }

        long heard = _heardUntil;
        foreach (TickerEntry entry in world.Match.Ticker.Entries)
        {
            if (entry.Tick <= heard)
            {
                continue;
            }

            _heardUntil = SimMath.Max(_heardUntil, entry.Tick);
            DefinitionId? wanted = entry switch
            {
                ContractSigned signed when signed.Side != world.Seat => signed.Good,
                TraderAnnounced { Wants: true } announced => announced.Good,
                _ => null,
            };
            if (wanted is not DefinitionId id || world.Outlook.IndexOf(id) is not (>= 0 and int good))
            {
                continue;
            }

            double spent = 0d;
            foreach (Rumour rumour in _rumours)
            {
                spent += rumour.Paid;
            }

            int amount = SimMath.Min(world.Rules.RumourLot, SimMath.Min(world.Outlook.Market.ShelfOf(id) / world.Rules.RumourShelfOneIn, world.Home.Room - world.Home.StockOf(good)));
            double cost = world.Outlook.CostOf(good, amount);
            if (amount > 0 && spent + cost <= world.Character.RumourCredits && cost <= world.Cash - world.PutAside
                && world.Outlook.Market.PriceOf(id) <= Credits.Of(world.Outlook.Market.Goods[good].Price) && world.Does(MatchOrder.BuyGood(world.Seat, id, amount)))
            {
                _rumours.Add(new Rumour(good, amount, cost, world.Seconds + world.Character.RumourSeconds));
            }
        }
    }
}
