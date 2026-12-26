using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// What a Bot in business does with Shares, in this order: it stays its own, goes on with a buyout or starts one it can see through, stops one of
/// a rival when that is cheap, and puts what it has left into Shares that pay.
/// </summary>
internal sealed class ShareDirector
{
    private readonly Dictionary<SideId, int> _rescues = [];
    private SideId? _target;
    private double _nextLookAt;

    /// <summary>The rival it is buying out; null while it isn't.</summary>
    public SideId? Target => _target;

    public void Tick(BusinessWorld world, double bestReturn)
    {
        const double LookSeconds = 0.5d;
        if (world.Economy is not { Shares: ShareRecord shares, Buyouts: BuyoutRecord buyouts })
        {
            return;
        }

        Defend(world, shares, buyouts);
        Attack(world, shares, buyouts);
        if (world.Seconds < _nextLookAt)
        {
            return;
        }

        _nextLookAt = world.Seconds + LookSeconds;
        Rescue(world, shares, buyouts);
        KeepApart(world, buyouts);
        if (world.SecondsLeft < world.Rules.SellSharesBeforeBellSeconds)
        {
            CashIn(world);
        }
        else
        {
            Invest(world, bestReturn);
        }
    }

    /// <summary>
    /// Takes Shares of its Team back from a rival whose Final Call is about to run out. It waits for the last moment, as the rival has to
    /// start the clock anew then, and gathers Credits meanwhile.
    /// </summary>
    private static void Defend(BusinessWorld world, ShareRecord shares, BuyoutRecord buyouts)
    {
        foreach (FinalCall call in world.FinalCalls())
        {
            if (!world.Match.AreAllies(call.Side, world.Seat) || world.Match.SharesOf(call.Side) is not SideShares held
                || MostHolding(world, held, call.Buyer) is not SideId holder || world.Match.SharePriceOf(call.Side, holder) is not Credits asked)
            {
                continue;
            }

            int takes = world.HeldByTeam(held, call.Buyer) - buyouts.SharesNeeded + 1;
            double price = BusinessWorld.ToDouble(asked);
            double left = TickRate.SecondsOf(call.EndsAt - world.Match.Tick);
            double deadline = world.Rules.DefenceMarginSeconds + ((takes - 1) * shares.WaitSeconds);
            world.PutAside += price * takes;
            if (left <= deadline + world.Rules.DefenceGatherSeconds && world.FightPurse < price * takes)
            {
                world.SellUntil(world.Cash + (price * takes) - world.FightPurse, everything: left <= deadline);
            }

            if (left <= deadline)
            {
                BuyShare(world, call.Side, holder, asked);
            }
        }
    }

    /// <summary>Buys open Shares of its own when a rival already has so many that the open ones alone would do.</summary>
    private static void KeepApart(BusinessWorld world, BuyoutRecord buyouts)
    {
        if (world.Match.SharesOf(world.Seat) is not { Open: > 0 } own || world.Match.SharePricesOf(world.Seat) is not SharePrices prices)
        {
            return;
        }

        foreach (SideId rival in world.Rivals())
        {
            int held = world.HeldByTeam(own, rival);
            if (held >= world.Rules.WorryingShares && held + own.Open >= buyouts.SharesNeeded && BusinessWorld.ToDouble(prices.Open) <= world.Cash - world.PutAside)
            {
                BuyShare(world, world.Seat, null, prices.Open);
                return;
            }
        }
    }

    private void Attack(BusinessWorld world, ShareRecord shares, BuyoutRecord buyouts)
    {
        double purse = world.FightPurse + (world.SpareGoodsValue() * (world.Rules.SpareGoodsForAttackPerMille / 1000d)) - world.PutAside;
        if (_target is SideId old && (world.Match.IsBranch(old) || world.Match.IsDefeated(old) || IsBehind(world, old) || CostOfBuyout(world, shares, buyouts, old) > purse))
        {
            _target = null;
        }

        if (_target == null && world.Seconds >= world.Character.AttackFromSeconds)
        {
            double least = double.PositiveInfinity;
            foreach (SideId rival in world.Rivals())
            {
                double cost = CostOfBuyout(world, shares, buyouts, rival);
                if (cost < least && !IsBehind(world, rival) && cost * world.Character.AttackPursePerMille / 1000d <= purse)
                {
                    (_target, least) = (rival, cost);
                }
            }
        }

        if (_target is not SideId target || world.Match.SharesOf(target) is not SideShares held || world.Match.SharePricesOf(target) is not SharePrices prices)
        {
            return;
        }

        int need = buyouts.SharesNeeded - world.HeldByTeam(held, world.Seat);
        SideId? holder = held.Open > 0 ? null : HolderToBuyFrom(world, held);
        Credits asked = world.Match.SharePriceOf(target, holder) ?? prices.Held;
        double next = BusinessWorld.ToDouble(held.Open > 0 && need <= 0 ? prices.Held : asked);
        // During the Final Call it keeps enough to take back what the rival takes.
        world.PutAside += need > 0 ? CostOfBuyout(world, shares, buyouts, target) : next;
        // While the clock runs it goes on buying what costs it little, so that one Share taken back doesn't stop it.
        if ((need <= 0 && next > world.FightPurse * (world.Rules.SmallSharePerMille / 1000d)) || world.Match.ShareWaitOf(world.Seat, target) > 0)
        {
            return;
        }

        if (world.FightPurse < next)
        {
            world.SellUntil(world.Cash + next - world.FightPurse, everything: false);
        }

        BuyShare(world, target, holder, asked);
    }

    /// <summary>
    /// True when another rival is nearer to buying <paramref name="target"/>, or as near and worth more. Two that buy the same Side only take its Shares from each other,
    /// over and over, and pay for that.
    /// </summary>
    private static bool IsBehind(BusinessWorld world, SideId target)
    {
        if (world.Match.SharesOf(target) is not SideShares held)
        {
            return true;
        }

        int own = world.HeldByTeam(held, world.Seat);
        foreach (SideId rival in world.Rivals())
        {
            int theirs = world.HeldByTeam(held, rival);
            if (!world.Match.AreAllies(rival, target) && theirs >= world.Rules.ContestedShares && (theirs > own || (theirs == own && world.Match.WorthOf(rival)?.Worth > world.Match.WorthOf(world.Seat)?.Worth)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What it takes from now on to get enough Shares of <paramref name="rival"/> and to pay off whoever else holds some.</summary>
    private static double CostOfBuyout(BusinessWorld world, ShareRecord rules, BuyoutRecord buyouts, SideId rival)
    {
        if (world.Match.SharesOf(rival) is not SideShares held || world.Match.SharePricesOf(rival) is not SharePrices prices)
        {
            return double.PositiveInfinity;
        }

        int open = held.Open;
        int sold = SimMath.Max(0, SideShares.Total - rules.OpeningOwn - open);
        double plain = BusinessWorld.ToDouble(prices.Open) / (1d + (rules.StepPerMille * sold / 1000d));
        double cost = 0d;
        int others = 0;

        // What it holds of itself may cost more than what others hold.
        double raise = BusinessWorld.ToDouble(world.Match.SharePriceOf(rival, rival)!.Value) / SimMath.Max(1d, BusinessWorld.ToDouble(prices.Held));
        foreach (SideId? holder in world.KnownHoldersOf(held))
        {
            others += holder is SideId side && !world.Match.AreAllies(side, world.Seat) && side != rival ? 1 : 0;
        }

        for (int need = buyouts.SharesNeeded - world.HeldByTeam(held, world.Seat); need > 0; need--)
        {
            double price = plain * (1d + (rules.StepPerMille * sold / 1000d));
            if (open > 0)
            {
                open--;
                sold++;
            }
            else
            {
                price *= world.Match.HeldSharePricePerMille / 1000d;
                price *= others == 0 ? raise : 1d;
                others = SimMath.Max(0, others - 1);
            }

            cost += price;
        }

        return cost + (others * plain * (1d + (rules.StepPerMille * sold / 1000d)));
    }

    /// <summary>Takes a Share of somebody else from a rival that is about to buy them out, when that costs little of what it has.</summary>
    private void Rescue(BusinessWorld world, ShareRecord shares, BuyoutRecord buyouts)
    {
        foreach (FinalCall call in world.FinalCalls())
        {
            if (world.Match.AreAllies(call.Side, world.Seat) || world.Match.AreAllies(call.Buyer, world.Seat)
                || _rescues.GetValueOrDefault(call.Side) >= world.Character.MostRescues || world.Match.WorthOf(call.Side) is not { Worth.Hundredths: > 0 }
                || TickRate.SecondsOf(call.EndsAt - world.Match.Tick) > world.Rules.RescueLastSeconds + shares.WaitSeconds
                || world.Match.SharesOf(call.Side) is not SideShares held || world.HeldByTeam(held, call.Buyer) > buyouts.SharesNeeded
                || MostHolding(world, held, call.Buyer) is not SideId holder || world.Match.SharePriceOf(call.Side, holder) is not Credits asked)
            {
                continue;
            }

            if (BusinessWorld.ToDouble(asked) <= (world.Cash - world.PutAside) * world.Character.RescuePerMille / 1000d)
            {
                _rescues[call.Side] = _rescues.GetValueOrDefault(call.Side) + 1;
                BuyShare(world, call.Side, holder, asked);
                return;
            }
        }
    }

    /// <summary>Puts what it has no better use for into Shares: those of rivals for the dividend, its own to be left alone.</summary>
    private static void Invest(BusinessWorld world, double bestReturn)
    {
        double spare = world.Rules.InvestmentReservePerMille / 1000d;
        double free = world.Cash - world.PutAside - world.Committed;
        double hurry = world.Character.RivalSharesBySeconds > 0 ? SimMath.Min(1d, world.Seconds / world.Character.RivalSharesBySeconds) : 1d;
        int wanted = (int)SimMath.Floor((world.Character.RivalShares * hurry) + 0.001d);
        foreach (SideId rival in world.Rivals())
        {
            if (world.Match.SharesOf(rival) is { Open: > 0 } shares && shares.HeldBy(world.Seat) < wanted && world.Match.SharePricesOf(rival) is SharePrices prices
                && BusinessWorld.ToDouble(prices.Open) * spare <= free && BuyShare(world, rival, null, prices.Open))
            {
                return;
            }
        }

        if (bestReturn <= 0d && world.Match.SharesOf(world.Seat) is { Open: > 0 } own && own.HeldBy(world.Seat) < world.Character.OwnShares
            && world.Match.SharePricesOf(world.Seat) is SharePrices ownPrices && BusinessWorld.ToDouble(ownPrices.Open) * spare <= free)
        {
            BuyShare(world, world.Seat, null, ownPrices.Open);
        }
    }

    /// <summary>Sells the Shares it holds of rivals just before the Closing Bell: they count for nothing there, their price does.</summary>
    private void CashIn(BusinessWorld world)
    {
        foreach (SideId rival in world.Rivals())
        {
            if (rival != _target && world.Match.SharesOf(rival) is SideShares held && held.HeldBy(world.Seat) > 0 && world.Match.SharePricesOf(rival, world.Seat) is SharePrices prices)
            {
                world.Submit(MatchOrder.SellShare(world.Seat, rival, new Credits(prices.Sale.Hundredths * 9 / 10)));
            }
        }
    }

    private static bool BuyShare(BusinessWorld world, SideId of, SideId? holder, Credits price) =>
        world.Match.ShareWaitOf(world.Seat, of) == 0 && world.Does(MatchOrder.BuyShare(world.Seat, of, holder, new Credits(price.Hundredths * 11 / 10)));

    /// <summary>The Side of <paramref name="buyer"/>'s Team that holds most of <paramref name="shares"/>.</summary>
    private static SideId? MostHolding(BusinessWorld world, SideShares shares, SideId buyer)
    {
        SideId?[] holders = world.KnownHoldersOf(shares);
        SideId? most = null;
        int held = 0;
        foreach (SideId? holder in holders)
        {
            int theirs = holder is SideId side && world.Match.AreAllies(side, buyer) ? holders.Count(each => each == side) : 0;
            (most, held) = theirs > held ? (holder, theirs) : (most, held);
        }

        // Nobody it knows of: then it is the gentleman, whoever that is.
        return most ?? (holders.Contains(SideId.Neutral) ? SideId.Neutral : null);
    }

    /// <summary>Whom to take a Share from: a third Side before the one it is about, who would have the Credits to fight back.</summary>
    private static SideId? HolderToBuyFrom(BusinessWorld world, SideShares shares)
    {
        SideId? chosen = null;
        foreach (SideId? holder in world.KnownHoldersOf(shares))
        {
            if (holder is SideId side && !world.Match.AreAllies(side, world.Seat) && (chosen == null || chosen == shares.Side))
            {
                chosen = side;
            }
        }

        return chosen;
    }
}
