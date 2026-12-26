using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// The daily trade of a Bot in business. Its lines sell what a base has no use for and buy what its factories and people lack, each up to the price that
/// is still worth it. In Debt, when lines buy nothing, it buys by hand, and it sells by hand to pay off what it doesn't want to owe.
/// </summary>
internal sealed class TradeDirector
{
    private readonly List<Pace> _upkeep = [];
    private readonly Dictionary<SideId, Need[]> _needs = [];

    /// <summary>What everybody the Bot feeds uses up a minute, in the cheaper of what they take.</summary>
    public IReadOnlyList<Pace> Upkeep => _upkeep;

    /// <summary>What a base wants to have of a Good, and the most it pays for one to get there.</summary>
    private readonly record struct Need(int UpTo, double Price);

    public void CountUpkeep(BusinessWorld world)
    {
        _upkeep.Clear();
        foreach (OwnBase home in world.Bases)
        {
            if (home.Faction.Upkeep is UpkeepRecord upkeep && FoodOf(world, upkeep) is >= 0 and int food)
            {
                _upkeep.Add(new Pace(food, -upkeep.AmountFor(world.Match.UnitCountOf(home.Side)) * 60d / world.Economy.SettlementSeconds));
            }
        }
    }

    /// <summary>Works out what each base has to keep for its factories and its people, and pays that much heed to it for the rest of the decision.</summary>
    public void Prepare(BusinessWorld world, WorkPlan now)
    {
        foreach (OwnBase home in world.Bases)
        {
            if (!_needs.TryGetValue(home.Side, out Need[]? needs))
            {
                needs = new Need[world.Outlook.Count];
                _needs.Add(home.Side, needs);
            }

            Array.Clear(needs);
            for (int i = 0; i < now.Jobs.Count; i++)
            {
                if (now.Jobs[i].Side == home.Side && now.Hands[i] > 0)
                {
                    NeedInputs(world, home, now.Jobs[i], now.Hands[i], needs);
                }
            }

            if (home.Faction.Upkeep is UpkeepRecord upkeep)
            {
                NeedFood(world, home, upkeep, needs);
            }
        }
    }

    public void Tick(BusinessWorld world)
    {
        PayOff(world);
        foreach (OwnBase home in world.Bases)
        {
            MarketLines lines = world.Match.MarketLinesOf(home.Side)!;
            Need[] needs = _needs[home.Side];
            for (int i = 0; i < world.Outlook.Count; i++)
            {
                SetLines(world, home, lines.Of(world.Outlook.Market.Goods[i].Id), i, needs[i]);
                BuyOnDebt(world, home, i, needs[i]);
            }
        }
    }

    /// <summary>
    /// Holds food for the next settlements, as those who lack it then pay whatever it costs. All it has of either Good counts, so that it doesn't sell the one when the
    /// other gets cheaper; what it lacks it wants in the cheaper one.
    /// </summary>
    private static void NeedFood(BusinessWorld world, OwnBase home, UpkeepRecord upkeep, Need[] needs)
    {
        int meals = upkeep.AmountFor(world.Match.UnitCountOf(home.Side)) * world.Rules.UpkeepSettlements;
        int missing = meals;
        foreach (DefinitionId? kind in (ReadOnlySpan<DefinitionId?>)[upkeep.Good, upkeep.OtherGood])
        {
            if (kind is DefinitionId good && world.Outlook.IndexOf(good) is >= 0 and int index)
            {
                int stock = SimMath.Min(missing, home.StockOf(index));
                home.Keep(index, stock);
                missing -= stock;
            }
        }

        if (missing > 0 && FoodOf(world, upkeep) is >= 0 and int food)
        {
            double price = world.Outlook.Market.Goods[food].Price * world.Rules.FoodPricePerMille / 1000d;
            home.Keep(food, missing);
            needs[food] = new Need(SimMath.Max(needs[food].UpTo, home.KeepOf(food)), SimMath.Max(needs[food].Price, price));
        }
    }

    /// <summary>The cheaper of the Goods that <paramref name="upkeep"/> takes; -1 when none is traded.</summary>
    private static int FoodOf(BusinessWorld world, UpkeepRecord upkeep)
    {
        int first = world.Outlook.IndexOf(upkeep.Good);
        int other = upkeep.OtherGood is DefinitionId good ? world.Outlook.IndexOf(good) : -1;
        return first >= 0 && other >= 0 && world.Outlook.Market.PriceOf(upkeep.OtherGood!.Value) < world.Outlook.Market.PriceOf(upkeep.Good) ? other
            : first >= 0 ? first : other;
    }

    /// <summary>What <paramref name="hands"/> at <paramref name="job"/> use up for a while; a piece may cost what the job still earns something with.</summary>
    private static void NeedInputs(BusinessWorld world, OwnBase home, Job job, int hands, Need[] needs)
    {
        double costs = 0d;
        double brings = 0d;
        foreach (Pace pace in job.Paces)
        {
            double value = pace.PerMinute * BusinessWorld.ToDouble(world.Outlook.Market.PriceOf(world.Outlook.Market.Goods[pace.Good].Id));
            costs -= SimMath.Min(0d, value);
            brings += SimMath.Max(0d, value);
        }

        if (costs <= 0d)
        {
            return;
        }

        double worth = brings * (world.Rules.InputMarginPerMille / 1000d) / costs;
        foreach (Pace pace in job.Paces)
        {
            if (pace.PerMinute >= 0d)
            {
                continue;
            }

            GoodRecord good = world.Outlook.Market.Goods[pace.Good];
            int amount = SimMath.Max(world.Rules.LeastInput, (int)SimMath.Ceiling(-pace.PerMinute * hands * world.Rules.InputSeconds / 60d));
            double price = SimMath.Min(good.Price * (double)world.Rules.DearestInputTimes, BusinessWorld.ToDouble(world.Outlook.Market.PriceOf(good.Id)) * worth);
            needs[pace.Good] = new Need(SimMath.Min(home.Room, needs[pace.Good].UpTo + amount), SimMath.Max(needs[pace.Good].Price, price));
            home.Keep(pace.Good, amount);
        }
    }

    /// <summary>Sets the lines on the Good at <paramref name="index"/> when they are off by enough to matter.</summary>
    private static void SetLines(BusinessWorld world, OwnBase home, GoodLines lines, int index, Need need)
    {
        GoodRecord good = world.Outlook.Market.Goods[index];
        int keep = home.KeepOf(index);
        bool isFull = home.StockOf(index) > keep + ((home.Room - keep) * (world.Rules.SellOffRoomOneIn - 1) / world.Rules.SellOffRoomOneIn);
        double floor = isFull ? 0d : SimMath.Max(good.Price * world.Character.PatiencePerMille / 1000d, world.Outlook.FloorOf(index));
        if (lines.Sell == null || IsOff(lines.Sell.Keep, keep) || lines.Sell.Above != BusinessWorld.ToCredits(floor))
        {
            world.Submit(MatchOrder.SetSellLine(home.Side, good.Id, keep, BusinessWorld.ToCredits(floor)));
        }

        if (need.UpTo <= 0)
        {
            if (lines.Buy != null)
            {
                world.Submit(MatchOrder.ClearBuyLine(home.Side, good.Id));
            }
        }
        else if (lines.Buy == null || IsOff(lines.Buy.UpTo, need.UpTo) || IsOff(BusinessWorld.ToDouble(lines.Buy.Below), need.Price))
        {
            world.Submit(MatchOrder.SetBuyLine(home.Side, good.Id, need.UpTo, BusinessWorld.ToCredits(need.Price)));
        }
    }

    private static bool IsOff(double now, double wanted) => SimMath.Abs(now - wanted) > SimMath.Max(1.5d, wanted * 0.25d);

    private static void BuyOnDebt(BusinessWorld world, OwnBase home, int index, Need need)
    {
        GoodRecord good = world.Outlook.Market.Goods[index];
        int missing = need.UpTo - home.StockOf(index);
        if (missing <= 0 || world.Cash > 0d || world.InputPurse <= 0d || BusinessWorld.ToDouble(world.Outlook.Market.PriceOf(good.Id)) > need.Price)
        {
            return;
        }

        int amount = SimMath.Min(SimMath.Min(world.Rules.SaleLot, missing), world.Outlook.Market.ShelfOf(good.Id));
        if (amount > 0 && world.Outlook.CostOf(index, amount) <= world.InputPurse)
        {
            world.Submit(MatchOrder.BuyGood(home.Side, good.Id, amount));
        }
    }

    /// <summary>Sells what it can do without while it owes more than it likes to, and whatever it has while it owes all it may.</summary>
    private static void PayOff(BusinessWorld world)
    {
        double limit = world.DebtLimit;
        double owed = -world.Cash;
        if (owed <= 0d)
        {
            return;
        }

        if (owed > world.BaseDebtShare * limit)
        {
            world.SellUntil(-world.BaseDebtShare * limit, everything: false);
        }

        // Only what it may not even buy is worth less to it than Credits: anything else it would have to buy back.
        if (-world.Cash >= limit)
        {
            world.SellUntil(-limit * (world.Rules.DebtReliefPerMille / 1000d), everything: true);
        }
    }
}
