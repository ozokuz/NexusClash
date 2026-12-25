using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// What one decision of a Bot in business sees and does: its purse, the bases it gives Orders for, the Market, and the Orders it
/// gives, each checked by the match like a player's. It asks the match only for what its Side may know.
/// </summary>
internal sealed class BusinessWorld
{
    private readonly List<OwnBase> _bases = [];

    public BusinessWorld(Match match, SideId seat, IOrderSink sink, BusinessBotRecord rules, BotCharacterRecord character, MarketOutlook outlook, BotGroundPaths paths)
    {
        Match = match;
        Seat = seat;
        Sink = sink;
        Rules = rules;
        Character = character;
        Outlook = outlook;
        Paths = paths;
        Economy = match.Mode.Economy!;
        Books = match.BooksOf(seat)!;
        _bases.Add(new OwnBase(this, seat));
        foreach (SideId side in match.Control.SidesOf(seat))
        {
            if (side != seat)
            {
                _bases.Add(new OwnBase(this, side));
            }
        }
    }

    public Match Match { get; }
    public SideId Seat { get; }
    public IOrderSink Sink { get; }
    public BusinessBotRecord Rules { get; }
    public BotCharacterRecord Character { get; }
    public MarketOutlook Outlook { get; }
    public BotGroundPaths Paths { get; }
    public EconomyRecord Economy { get; }
    public SideBooks Books { get; }

    /// <summary>The Bot's own base, then those of its Branches.</summary>
    public IReadOnlyList<OwnBase> Bases => _bases;

    /// <summary>The base the Bot started with, the only one that can grow.</summary>
    public OwnBase Home => _bases[0];

    public double Seconds => TickRate.SecondsOf(Match.Tick);

    /// <summary>How long until the Closing Bell, in seconds.</summary>
    public double SecondsLeft => Match.ClosingBellTick is long bell ? TickRate.SecondsOf(bell - Match.Tick) : double.PositiveInfinity;

    /// <summary>Its Credits; below zero in Debt.</summary>
    public double Cash => ToDouble(Books.Credits);

    public double DebtLimit => ToDouble(Match.DebtLimitOf(Seat));

    /// <summary>Credits put aside in this decision for what matters more than whatever asks next.</summary>
    public double PutAside { get; set; }

    /// <summary>The share of the Debt limit it borrows for its base now.</summary>
    public double BaseDebtShare => (Seconds < Character.EarlyUntilSeconds ? Character.EarlyDebtPerMille : Character.LateDebtPerMille) / 1000d;

    /// <summary>What it lets itself spend on its base now.</summary>
    public double BasePurse => Cash + (BaseDebtShare * DebtLimit) - PutAside;

    /// <summary>What it can spend when it is about being bought out or buying out.</summary>
    public double FightPurse => Cash + (Character.FightDebtPerMille / 1000d * DebtLimit);

    public static double ToDouble(Credits credits) => credits.Hundredths / 100d;

    public static Credits ToCredits(double credits) => new((long)SimMath.Ceiling(credits * 100d));

    public OrderOutcome Submit(MatchOrder order) => Sink.Submit(Seat, order);

    public bool Does(MatchOrder order) => Submit(order).Rejection == OrderRejection.None;

    /// <summary>What <paramref name="goods"/> cost <paramref name="home"/>: the missing ones at today's price, those it has at what they would bring. Infinite when they can't be had.</summary>
    public double CostOf(OwnBase home, GoodAmounts goods)
    {
        double cost = 0d;
        foreach (GoodAmount amount in goods)
        {
            int index = Outlook.IndexOf(amount.Good);
            int stock = home.StockOf(amount.Good);
            int missing = SimMath.Max(0, amount.Amount - stock);
            if (missing > 0 && (index < 0 || amount.Amount > home.Room))
            {
                return double.PositiveInfinity;
            }

            cost += index < 0 ? 0d : Outlook.CostOf(index, missing) + Outlook.SaleOf(index, amount.Amount - missing);
        }

        return cost;
    }

    /// <summary>What it has to pay the Market for what <paramref name="home"/> lacks of <paramref name="goods"/>; infinite when the Shelves haven't got it.</summary>
    public double PriceOfMissing(OwnBase home, GoodAmounts goods)
    {
        double cost = 0d;
        foreach (GoodAmount amount in goods)
        {
            int missing = amount.Amount - home.StockOf(amount.Good);
            int index = Outlook.IndexOf(amount.Good);
            if (missing > 0)
            {
                cost += index < 0 || amount.Amount > home.Room ? double.PositiveInfinity : Outlook.CostOf(index, missing);
            }
        }

        return cost;
    }

    /// <summary>Buys what <paramref name="home"/> lacks of <paramref name="goods"/>; false when it still lacks something.</summary>
    public bool BuyMissing(OwnBase home, GoodAmounts goods)
    {
        bool hasAll = true;
        foreach (GoodAmount amount in goods)
        {
            int missing = amount.Amount - home.StockOf(amount.Good);
            if (missing > 0)
            {
                hasAll &= Outlook.IndexOf(amount.Good) >= 0 && Does(MatchOrder.BuyGood(home.Side, amount.Good, missing));
            }
        }

        return hasAll;
    }

    /// <summary>What the Goods it could do without would bring now, in all its bases.</summary>
    public double SpareGoodsValue()
    {
        double value = 0d;
        for (int i = 0; i < Outlook.Count; i++)
        {
            int spare = 0;
            foreach (OwnBase home in _bases)
            {
                spare += SimMath.Max(0, home.StockOf(i) - home.KeepOf(i));
            }

            value += Outlook.SaleOf(i, spare);
        }

        return value;
    }

    /// <summary>
    /// Sells by hand until it has <paramref name="cash"/>, those Goods first whose Shelf is least full. It keeps what its bases need, unless <paramref name="everything"/> may go.
    /// </summary>
    public void SellUntil(double cash, bool everything)
    {
        const int Lot = 5;
        for (int sales = 0; sales < 24 && Cash < cash; sales++)
        {
            OwnBase? seller = null;
            int good = -1;
            double best = 0d;
            foreach (OwnBase home in _bases)
            {
                for (int i = 0; i < Outlook.Count; i++)
                {
                    if (home.StockOf(i) - (everything ? 0 : home.KeepOf(i)) <= 0)
                    {
                        continue;
                    }

                    GoodRecord record = Outlook.Market.Goods[i];
                    double fullness = (double)record.NormalShelf / SimMath.Max(1, Outlook.Market.ShelfOf(record.Id));
                    if (fullness > best)
                    {
                        (seller, good, best) = (home, i, fullness);
                    }
                }
            }

            if (seller == null)
            {
                return;
            }

            int amount = SimMath.Min(Lot, seller.StockOf(good) - (everything ? 0 : seller.KeepOf(good)));
            if (!Does(MatchOrder.SellGood(seller.Side, Outlook.Market.Goods[good].Id, amount)))
            {
                return;
            }
        }
    }

    /// <summary>The Final Calls that run now; a Share bought meanwhile may stop one.</summary>
    public FinalCall[] FinalCalls() => [.. Match.FinalCalls];

    /// <summary>The rivals still their own, in Seat order.</summary>
    public List<SideId> Rivals()
    {
        List<SideId> rivals = [];
        foreach (SideId side in MatchFormats.Sides(Match.Settings.Format))
        {
            if (!Match.AreAllies(side, Seat) && !Match.IsBranch(side) && !Match.IsDefeated(side))
            {
                rivals.Add(side);
            }
        }

        return rivals;
    }

    /// <summary>How many Shares of <paramref name="of"/> the Team of <paramref name="holder"/> holds.</summary>
    public int HeldByTeam(SideShares of, SideId holder)
    {
        ArgumentNullException.ThrowIfNull(of);
        int held = 0;
        foreach (SideId? each in of.Holders)
        {
            held += each is SideId side && Match.AreAllies(side, holder) ? 1 : 0;
        }

        return held;
    }
}
