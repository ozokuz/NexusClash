using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// What one decision of a Bot in business sees and does: its purse, the bases it gives Orders for, the Market, and the Orders it
/// gives, each checked by the match like a player's. It asks the match only for what its Side may know.
/// </summary>
internal sealed class BusinessWorld : IDesk
{
    private readonly List<OwnBase> _bases = [];
    private List<ErrandHand>? _errands;

    public BusinessWorld(Match match, SideId seat, IOrderSink sink, BusinessBotRecord rules, BotCharacterRecord character, MarketOutlook outlook, BotGroundPaths paths, Dictionary<EntityId, FactoryRecipeRecord> wanted, Sight sight)
    {
        Sight = sight;
        Match = match;
        Seat = seat;
        Sink = sink;
        Rules = rules;
        Character = character;
        Outlook = outlook;
        Paths = paths;
        Wanted = wanted;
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

    /// <summary>What the Bot has on its screen.</summary>
    public Sight Sight { get; }
    public SideId Seat { get; }
    public IOrderSink Sink { get; }
    public BusinessBotRecord Rules { get; }
    public BotCharacterRecord Character { get; }
    public MarketOutlook Outlook { get; }
    public BotGroundPaths Paths { get; }
    public EconomyRecord Economy { get; }

    /// <summary>The recipe each site was started for, until the finished factory is switched to it.</summary>
    public Dictionary<EntityId, FactoryRecipeRecord> Wanted { get; }

    public SideBooks Books { get; }

    /// <summary>The Bot's own base, then those of its Branches.</summary>
    public IReadOnlyList<OwnBase> Bases => _bases;

    /// <summary>The base the Bot started with, the only one that can grow.</summary>
    public OwnBase Home => _bases[0];

    public double Seconds => TickRate.SecondsOf(Match.Tick);

    /// <summary>How long until the Closing Bell, in seconds.</summary>
    public double SecondsLeft => Match.ClosingBellTick is long bell ? TickRate.SecondsOf(bell - Match.Tick) : double.PositiveInfinity;

    /// <summary>Its Credits without what it bid for a lot it leads; below zero in Debt.</summary>
    public double Cash => ToDouble(Books.Credits - Match.BidOf(Seat));

    public double DebtLimit => ToDouble(Match.DebtLimitOf(Seat));

    /// <summary>Credits put aside in this decision for what matters more than whatever asks next.</summary>
    public double PutAside { get; set; }

    /// <summary>The share of the Debt limit it borrows for its base now.</summary>
    public double BaseDebtShare => (Seconds < Character.EarlyUntilSeconds ? Character.EarlyDebtPerMille : Character.LateDebtPerMille) / 1000d;

    /// <summary>What it lets itself spend on its base now.</summary>
    public double BasePurse => Cash + (BaseDebtShare * DebtLimit) - PutAside;

    /// <summary>What its projects still have to pay for.</summary>
    public double Committed { get; set; }

    /// <summary>What it lets itself spend on inputs and food, which earn more than the Debt for them costs, short of the limit.</summary>
    public double InputPurse => Cash + (Rules.QuickDebtPerMille / 1000d * DebtLimit);

    /// <summary>What it lets itself spend on <paramref name="idea"/>: more than usual when that soon pays for itself, as paying off Debt first would only cost it.</summary>
    public double PurseFor(Idea idea)
    {
        double seconds = idea.Gain > 0d ? idea.Cost / idea.Gain * 60d : double.PositiveInfinity;
        double share = seconds <= Rules.QuickPaybackSeconds ? SimMath.Max(BaseDebtShare, Rules.QuickDebtPerMille / 1000d) : BaseDebtShare;
        return Cash + (share * DebtLimit) - PutAside;
    }

    /// <summary>What it can spend when it is about being bought out or buying out.</summary>
    public double FightPurse => Cash + (Character.FightDebtPerMille / 1000d * DebtLimit);

    /// <summary>How many more buildings that need a Claim <paramref name="side"/> has Claims for; no end of them in a match without Claims.</summary>
    public int FreeClaimsOf(SideId side) => Economy.Land == null ? int.MaxValue : Match.ClaimsOf(side) - Match.ClaimsInUseOf(side);

    public WorkDirector? Work { get; set; }

    public SideId? Target { get; set; }

    MatchView IDesk.View => Sight.View!;

    MatchDefinitions IDesk.Definitions => Match.Definitions;

    ValueList<ShockRecord> IDesk.Shocks => Match.Environment.Shocks;

    double IDesk.EarningsOfAll => Work!.Now.Value;

    PatienceRecord? IDesk.PatienceRules => Match.Environment.Patience;

    /// <summary>What one point of the shared patience is worth now, in Credits; 0 while there is enough or none to mind.</summary>
    public double PatiencePoint => Match.Environment.Patience == null ? 0d : PatienceDirector.WorthOfPoint(Match.Environment.Patience, Match.Patience, Work?.Now.Value ?? 0d, Home.Buildings.Count);

    double IDesk.FreightOfAll => Work!.Now.Freight;

    double IDesk.QuickPurse => InputPurse - PutAside;

    int IDesk.GoodCount => Outlook.Count;

    double IDesk.EarningsAt(EntityId building) => Sight.EarningsAt(building);

    double IDesk.CrewlessGainAt(EntityId building) => Sight.CrewlessGainAt(building);

    int IDesk.IndexOf(DefinitionId good) => Outlook.IndexOf(good);

    GoodRecord IDesk.GoodAt(int index) => Outlook.Market.Goods[index];

    BurdenRecord IDesk.BurdenOf(DefinitionId kind) => Match.BurdenRecordOf(kind);

    double IDesk.PriceOf(int index) => ToDouble(Outlook.Market.PriceOf(Outlook.Market.Goods[index].Id));

    double IDesk.SaleOf(int index, int amount) => Outlook.SaleOf(index, amount);

    double IDesk.CostOf(int index, int amount) => Outlook.CostOf(index, amount);

    int IDesk.ShelfOf(int index) => Outlook.Market.ShelfOf(Outlook.Market.Goods[index].Id);

    double IDesk.PaceOf(int index) => Work!.Now.PaceOf(index);

    int IDesk.StockOf(SideId side, int index) => _bases.Find(home => home.Side == side)?.StockOf(index) ?? 0;

    int IDesk.SpareOf(int index) => SimMath.Max(0, Home.StockOf(index) - Home.KeepOf(index));

    CardRecord IDesk.CardOf(DefinitionId card) => Match.CardRecordOf(card);

    (int Own, int Others) IDesk.FreightPassing(Vector3 place, float width) => LandPreview.FreightPassing(Sight.View!, Match.Definitions, Match.Settings, Seat, place, width);

    MatchModeRecord IDesk.Mode => Match.Mode;

    DefinitionId IDesk.World => Match.Environment.Id;

    DefinitionId IDesk.Faction => Match.FactionOf(Seat).Id;

    MatchFormat IDesk.Format => Match.Settings.Format;

    double IDesk.WorkerSpeed => Home.WorkerSpeed;

    double IDesk.HandWorth => SimMath.Max(Work!.LastHand, Rules.MoveGain);

    double IDesk.MetersTo(Vector3 place) => Home.FromHq(place);

    IReadOnlyList<ErrandHand> IDesk.Errands => _errands ??= FindErrands();

    bool IDesk.SendWorker(Vector3 place, Func<EntityId, MatchOrder> order)
    {
        if (Work!.Nearest(this, Home, place, onlyUnladen: true) is not UnitState worker || !Does(order(worker.Id)))
        {
            return false;
        }

        _errands = null;
        return true;
    }

    void IDesk.Keep(int index, int amount) => Home.Keep(index, amount);

    bool IDesk.SendReader(Vector3 place, double seconds) => Work!.SendReader(this, place, seconds);

    private List<ErrandHand> FindErrands()
    {
        List<ErrandHand> hands = [];
        foreach (UnitState worker in Home.Workers)
        {
            if (Match.DeliveryOf(worker.Id) is { } delivery)
            {
                hands.Add(new ErrandHand(worker.Id, delivery.Good, -1, false));
            }
            else if (Match.FetchOf(worker.Id) is { } fetch)
            {
                hands.Add(new ErrandHand(worker.Id, null, fetch.Spot, fetch.Load != null));
            }
            else if (Match.PostOf(worker.Id) is { } post)
            {
                hands.Add(new ErrandHand(worker.Id, null, post.Spot, post.IsThere));
            }
            else if (Match.IsAtGlade(worker.Id))
            {
                hands.Add(new ErrandHand(worker.Id, null, -1, false));
            }
        }

        return hands;
    }

    public static double ToDouble(Credits credits) => credits.Hundredths / 100d;

    public static Credits ToCredits(double credits) => new((long)SimMath.Ceiling(credits * 100d));

    public OrderOutcome Submit(MatchOrder order) => Sink.Submit(Seat, order);

    public bool Does(MatchOrder order) => Submit(order).Rejection == OrderRejection.None;

    /// <summary>
    /// What <paramref name="goods"/> cost <paramref name="home"/>: the missing ones at today's price, those it has at what they would bring. What no Shelf holds
    /// costs dearly, as it takes a while to come. Infinite when they can't be had at all.
    /// </summary>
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

            if (index >= 0)
            {
                int bought = SimMath.Min(missing, Outlook.Market.ShelfOf(amount.Good));
                cost += Outlook.CostOf(index, bought) + ((missing - bought) * (double)Rules.MissingGoodTimes * Outlook.Market.Goods[index].Price) + Outlook.SaleOf(index, amount.Amount - missing);
            }
        }

        return cost;
    }

    /// <summary>What it has to pay the Market now for what <paramref name="home"/> lacks of <paramref name="goods"/>, as far as the Shelves have it; infinite when it can't have them all.</summary>
    public double PriceOfMissing(OwnBase home, GoodAmounts goods)
    {
        double cost = 0d;
        foreach (GoodAmount amount in goods)
        {
            int missing = amount.Amount - home.StockOf(amount.Good);
            int index = Outlook.IndexOf(amount.Good);
            if (missing > 0)
            {
                cost += index < 0 || amount.Amount > home.Room ? double.PositiveInfinity : Outlook.CostOf(index, SimMath.Min(missing, Outlook.Market.ShelfOf(amount.Good)));
            }
        }

        return cost;
    }

    /// <summary>Buys what <paramref name="home"/> lacks of <paramref name="goods"/>, or as much of it as there is; false while it still lacks something.</summary>
    public bool BuyMissing(OwnBase home, GoodAmounts goods)
    {
        bool hasAll = true;
        foreach (GoodAmount amount in goods)
        {
            int missing = amount.Amount - home.StockOf(amount.Good);
            if (missing > 0)
            {
                int bought = Outlook.IndexOf(amount.Good) >= 0 ? SimMath.Min(missing, Outlook.Market.ShelfOf(amount.Good)) : 0;
                hasAll &= bought > 0 && Does(MatchOrder.BuyGood(home.Side, amount.Good, bought)) && bought == missing;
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
    /// Sells by hand until it has <paramref name="cash"/>, those Goods first whose Shelf, with what is lent from it, is least full. It keeps what its bases need, unless <paramref name="everything"/> may go.
    /// </summary>
    public void SellUntil(double cash, bool everything)
    {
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
                    double fullness = (double)record.NormalShelf / SimMath.Max(1, Outlook.Market.PricedShelfOf(record.Id));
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

            int amount = SimMath.Min(Rules.SaleLot, seller.StockOf(good) - (everything ? 0 : seller.KeepOf(good)));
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

    /// <summary>The ticker as this Seat reads it.</summary>
    public IEnumerable<TickerEntry> News => Observer.NewsFor(Match, Seat);

    /// <summary>The holder of each Share of <paramref name="of"/> as this Seat knows it: a gentleman is <see cref="SideId.Neutral"/>.</summary>
    public SideId?[] KnownHoldersOf(SideShares of) => of.HoldersAs(side => Match.Control.MayOrder(Seat, side));

    /// <summary>How many Shares of <paramref name="of"/> the Team of <paramref name="holder"/> holds, as far as this Seat knows.</summary>
    public int HeldByTeam(SideShares of, SideId holder)
    {
        ArgumentNullException.ThrowIfNull(of);
        int held = 0;
        foreach (SideId? each in KnownHoldersOf(of))
        {
            held += each is SideId side && Match.AreAllies(side, holder) ? 1 : 0;
        }

        return held;
    }
}
