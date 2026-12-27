using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Bot.Chances;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>Contests that Workers bring Goods to.</summary>
internal sealed partial class EventDirector
{
    /// <summary>Fills whatever hold still pays more for the next load than that and the way cost.</summary>
    private void Fill(Call call, FillHolds rules, FillHoldsView view)
    {
        PayPerCrate? pay = null;
        foreach (EventEffect reward in call.Record.Rewards)
        {
            pay ??= reward as PayPerCrate;
        }

        (int Good, double Gain) best = (-1, call.LabourOf(call.Way * 2d));
        foreach (HoldView hold in view.Holds)
        {
            int good = call.Desk.IndexOf(hold.Good);
            int coming = CarriersOf(call.Desk, hold.Good) * rules.PerTrip;
            int room = hold.Room - hold.Count - coming;
            if (good < 0 || room <= 0)
            {
                continue;
            }

            int load = SimMath.Min(rules.PerTrip, room);
            double each = BusinessWorld.ToDouble(hold.Price) * (pay?.PerMilleOf(hold.Count + coming) ?? 1000) / 1000d;
            double gain = (each * load * call.Nerve) - (call.CostOf(good, load) * (1000 + call.Desk.Rules.EventMarginPerMille) / 1000d);
            if (gain > best.Gain)
            {
                best = (good, gain);
            }
        }

        foreach (HoldView hold in view.Holds)
        {
            KeepLoads(call, call.Desk.IndexOf(hold.Good), rules.PerTrip, 0);
        }

        if (best.Good >= 0 && call.Now.SecondsLeft > call.Way * 2d)
        {
            Bring(call, best.Good, rules.PerTrip);
        }
    }

    /// <summary>Gives to a common work as much as what it hopes to have of it is worth, and stops when others leave it alone with it.</summary>
    private void Share(Call call, ShareWork rules, ShareWorkView view)
    {
        double whole = 0d;
        double there = 0d;
        for (int i = 0; i < view.Needs.Count; i++)
        {
            double price = call.Desk.IndexOf(view.Needs[i].Good) is >= 0 and int good ? call.Desk.GoodAt(good).Price : 0d;
            whole += view.Needs[i].Amount * price;
            there += view.Come(i) * price;
        }

        double gone = 1d - (call.Now.SecondsLeft / SimMath.Max(1d, call.Record.StaySeconds));
        if (view.IsDone || whole <= 0d || there / whole < gone - 0.5d)
        {
            return;
        }

        (int Good, double Gain) best = (-1, call.LabourOf(call.Way * 2d));
        for (int i = 0; i < view.Needs.Count; i++)
        {
            int good = call.Desk.IndexOf(view.Needs[i].Good);
            int room = view.Needs[i].Amount - view.Come(i) - (CarriersOf(call.Desk, view.Needs[i].Good) * rules.PerTrip);
            if (good < 0 || room <= 0)
            {
                continue;
            }

            KeepLoads(call, good, rules.PerTrip, 0);
            int load = SimMath.Min(rules.PerTrip, room);
            double gain = (call.Record.RoughWorth * call.Nerve * load * call.Desk.GoodAt(good).Price / whole) - call.CostOf(good, load);
            if (gain > best.Gain)
            {
                best = (good, gain);
            }
        }

        if (best.Good >= 0)
        {
            Bring(call, best.Good, rules.PerTrip);
        }
    }

    /// <summary>
    /// Shows one of the finest Goods it can get. The very finest is what everybody else thinks of too, so it draws one of as many as could collide and hopes that nobody else has the same.
    /// </summary>
    private void Show(Call call, ShowInSecret rules, ShowInSecretView view)
    {
        if (call.Desk.Errands.Count > 0 || HasShown(call.Desk, view))
        {
            return;
        }

        int rivals = Ploys.RivalsOf(call.Desk).Count;
        double prize = call.Record.RoughWorth * call.Nerve / (rivals + 1);
        List<int> goods = [];
        for (int i = 0; i < call.Desk.GoodCount; i++)
        {
            double cost = call.CostOf(i, rules.Amount);
            if (cost + call.LabourOf(call.Way * 2d) < prize && cost <= call.Desk.QuickPurse)
            {
                goods.Add(i);
            }
        }

        if (goods.Count == 0)
        {
            return;
        }

        // By normal price, the finest first, and in the order of the Market where two cost the same.
        goods.Sort((a, b) => call.Desk.GoodAt(b).Price != call.Desk.GoodAt(a).Price ? call.Desk.GoodAt(b).Price.CompareTo(call.Desk.GoodAt(a).Price) : a.CompareTo(b));
        Bring(call, goods[_picks.PickOf(call.Now.Id, Picks, SimMath.Min(goods.Count, rivals + 2))], rules.Amount);
    }

    private static bool HasShown(IDesk desk, ShowInSecretView view)
    {
        foreach (ShownCrate crate in view.Crates)
        {
            if (crate.Side == desk.Seat)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Asks for a job as long as that pays more than the Goods and the way, and then brings them.</summary>
    private void Offer(Call call, LowestOffer rules, LowestOfferView view)
    {
        if (view.IsDelivering)
        {
            if (!IsMine(call.Desk, view.Side))
            {
                return;
            }

            foreach (WantedView want in view.Wants)
            {
                int missing = want.Amount - want.Brought - (CarriersOf(call.Desk, want.Good) * rules.PerTrip);
                int good = call.Desk.IndexOf(want.Good);
                _kept[good] = SimMath.Max(0, want.Amount - want.Brought);
                if (missing > 0)
                {
                    // It gave its word, so whatever it takes.
                    BuyFor(call, good, SimMath.Min(missing, rules.PerTrip * SimMath.Max(1, call.Daring.MostHands)));
                    Vector3 place = call.Ground ?? default;
                    Sends(call, place, worker => MatchOrder.DeliverToEvent(call.Desk.Seat, [worker], call.Now.Id, want.Good));
                }
            }

            return;
        }

        double cost = 0d;
        double trips = 0d;
        foreach (WantedView want in view.Wants)
        {
            cost += call.Desk.IndexOf(want.Good) is >= 0 and int good ? call.CostOf(good, want.Amount) : double.PositiveInfinity;
            trips += SimMath.Ceiling(want.Amount / (double)rules.PerTrip);
        }

        double seconds = trips * call.Way * 2d;
        double floor = ((cost * (1000 + call.Desk.Rules.EventMarginPerMille) / 1000d) + call.LabourOf(seconds)) / SimMath.Max(0.5d, call.Nerve);
        double most = BusinessWorld.ToDouble(view.MostNext);
        if (!IsMine(call.Desk, view.Side) && most >= floor && seconds / SimMath.Max(1, call.Daring.MostHands) < rules.DeliverSeconds && cost <= call.Desk.QuickPurse
            && _picks.Delays.IsDue((call.Now.Id, Offers + (int)view.MostNext.Whole), call.Desk.Seconds, call.Desk.Rules.AnswerLeastSeconds, call.Desk.Rules.AnswerMostSeconds))
        {
            call.Desk.Does(MatchOrder.BidAtEvent(call.Desk.Seat, call.Now.Id, view.MostNext));
        }
    }

    /// <summary>Has less of the counted Good than anybody else as the time runs out, if it can sell that much.</summary>
    private void Shed(Call call, HoldLeastView view)
    {
        if (view.Good is not DefinitionId counted || call.Desk.IndexOf(counted) is not (>= 0 and int good) || call.Now.SecondsLeft > call.Desk.Rules.EventLastSeconds + _picks.PickOf(call.Now.Id, Lasts, call.Desk.Rules.EventLastSeconds))
        {
            return;
        }

        int own = 0;
        int least = int.MaxValue;
        bool counts = false;
        foreach (CountedSide side in view.Sides)
        {
            if (side.Side == call.Desk.Seat)
            {
                (own, counts) = (side.Amount, side.Counts);
            }
            else if (side.Counts && !IsMine(call.Desk, side.Side))
            {
                least = SimMath.Min(least, side.Amount);
            }
        }

        if (!counts || least == int.MaxValue || own <= SimMath.Max(0, least - 1))
        {
            return;
        }

        // It parts with what it needs itself only for a prize that pays for buying it again.
        int stock = call.Desk.StockOf(call.Desk.Seat, good);
        int amount = SimMath.Min(stock, own - SimMath.Max(0, least - 1));
        int needed = SimMath.Max(0, amount - call.Desk.SpareOf(good));
        double loss = needed == 0 ? 0d : call.Desk.CostOf(good, needed) - call.Desk.SaleOf(good, needed);
        if (amount > 0 && loss < call.Record.RoughWorth * call.Nerve)
        {
            call.Desk.Does(MatchOrder.SellGood(call.Desk.Seat, counted, amount));
        }
    }

    /// <summary>Keeps still about a Good that nobody may sell, or waits until it is dear and is the first to sell.</summary>
    private void Hush(Call call, KeepSilent rules, KeepSilentView view)
    {
        if (view.Good is not DefinitionId silent || call.Desk.IndexOf(silent) is not (>= 0 and int good) || view.Sellers.Count > 0)
        {
            return;
        }

        int spare = call.Desk.SpareOf(good);
        _kept[good] = call.Desk.StockOf(call.Desk.Seat, good) + rules.LatelySeconds;
        bool isLate = view.Steps > _picks.PickOf(call.Now.Id, Lasts, rules.Steps.Count);
        if (!isLate || !_picks.Dares(call.Now.Id, EventPicks.Betrays, call.Daring.DeceitPerMille) || spare <= 0)
        {
            return;
        }

        double prize = EffectWorth.Of(call.Record.Rewards, call.Values);
        if (call.Desk.SaleOf(good, spare) - (spare * (double)call.Desk.GoodAt(good).Price) > prize)
        {
            _kept.Remove(good);
            call.Desk.Does(MatchOrder.SellGood(call.Desk.Seat, silent, spare));
        }
    }

    private static int CarriersOf(IDesk desk, DefinitionId good)
    {
        int count = 0;
        foreach (ErrandHand hand in desk.Errands)
        {
            count += hand.Good == good ? 1 : 0;
        }

        return count;
    }

    /// <summary>Keeps as much as those who carry it, and <paramref name="more"/> besides, take each time.</summary>
    private void KeepLoads(Call call, int good, int perTrip, int more)
    {
        if (good >= 0 && (CarriersOf(call.Desk, call.Desk.GoodAt(good).Id) + more) * perTrip is > 0 and int amount)
        {
            _kept[good] = SimMath.Max(_kept.GetValueOrDefault(good), amount);
        }
    }

    /// <summary>Buys what is missing for one more load and sends somebody with it.</summary>
    private void Bring(Call call, int good, int perTrip)
    {
        if (call.FreeHands <= 0 || call.Ground is not Vector3 place || !IsReady(call.Desk))
        {
            return;
        }

        KeepLoads(call, good, perTrip, more: 1);
        BuyFor(call, good, _kept.GetValueOrDefault(good));
        DefinitionId id = call.Desk.GoodAt(good).Id;
        if (Sends(call, place, worker => MatchOrder.DeliverToEvent(call.Desk.Seat, [worker], call.Now.Id, id)))
        {
            KeepLoads(call, good, perTrip, more: 0);
        }
    }

    private static void BuyFor(Call call, int good, int amount)
    {
        int missing = SimMath.Min(call.Desk.ShelfOf(good), amount - call.Desk.StockOf(call.Desk.Seat, good));
        if (missing > 0 && call.Desk.CostOf(good, missing) <= call.Desk.QuickPurse)
        {
            call.Desk.Does(MatchOrder.BuyGood(call.Desk.Seat, call.Desk.GoodAt(good).Id, missing));
        }
    }
}
