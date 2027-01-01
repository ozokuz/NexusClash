using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The economy of a Match mode that has one (<see cref="EconomyRecord"/>): the Market, each Side's books and the trades that
/// move Goods and Credits between them. Trades are Orders and settle as those apply, one after the other. Everything else that
/// moves Credits happens in <see cref="TickEconomy"/>, once a tick after production. A mode without an economy holds and walks none of this.
/// </summary>
public sealed partial class Match
{
    private Market? _market;
    private Exchange? _exchange;

    /// <summary>Every Side's books, in Seat order; empty without an economy.</summary>
    private SideBooks[] _books = [];

    private MarketTicker? _ticker;
    private PriceHistory? _priceHistory;

    /// <summary>What the ticker of the match reports, names included; null when its mode has no Market.</summary>
    public MarketTicker? Ticker => _ticker;

    /// <summary>The past prices of every Good on the Market; null when the mode has none.</summary>
    public PriceHistory? PriceHistory => _priceHistory;

    /// <summary>The Market of the match; null when its mode has none.</summary>
    public Market? Market => _market;

    /// <summary>The Exchange on the Map; null without a Market, without a Map, or when the Map has no room for it, which stops no trade.</summary>
    public Exchange? Exchange => _exchange;

    /// <summary>How many ticks pass from one settlement to the next.</summary>
    private int TicksPerSettlement => (Mode.Economy?.SettlementSeconds ?? 0) * TickRate.TicksPerSecond;

    /// <summary>How long until the next settlement, in seconds.</summary>
    public float SecondsToSettlement => TicksPerSettlement == 0 ? 0f : TickRate.SecondsOf(TicksPerSettlement - (_tick % TicksPerSettlement));

    /// <summary>What <paramref name="side"/> has besides its Goods; null when the mode has no economy. A Branch has the books of its owner.</summary>
    public SideBooks? BooksOf(SideId side) => Array.Find(_books, books => books.Side == OwnerOf(side));

    /// <summary>What <paramref name="side"/> would use up if Upkeep were due now: as much of its other Good as it has in place of what its Stockpile lacks.</summary>
    public GoodAmounts UpkeepOf(SideId side)
    {
        if (FactionOf(side).Upkeep is not UpkeepRecord upkeep)
        {
            return [];
        }

        int due = upkeep.AmountFor(UnitCountOf(side));
        if (upkeep.OtherGood is not DefinitionId other)
        {
            return [new GoodAmount(upkeep.Good, due)];
        }

        int lacking = SimMath.Max(0, due - Goods.Available(side, GoodsContext.SideWide, upkeep.Good));
        int instead = SimMath.Min(lacking, Goods.Available(side, GoodsContext.SideWide, other));
        return [new GoodAmount(upkeep.Good, due - instead), new GoodAmount(other, instead)];
    }

    /// <summary>Opens the Market with its Shelves as full as they begin in this world and gives every Side its opening Credits.</summary>
    private void OpenEconomy()
    {
        if (Mode.Economy is not EconomyRecord economy)
        {
            return;
        }

        _market = new Market(economy, Definitions.Goods, Environment.OpeningShelves);
        OpenMarketLines(_market);
        _ticker = new MarketTicker(economy);
        _priceHistory = new PriceHistory(economy, _market);
        _books = [.. _sides.Select(side => new SideBooks(side, Credits.Of(economy.OpeningCredits), _market.Goods.Count))];
        OpenShares();
        OpenLand();
        OpenBrokerage();
        OpenBackMarket();
        OpenAuctionHouse();
        _sales = HasCards ? new SalesLedger(_market) : null;
        OpenShocks();
    }

    /// <summary>Stands the Exchange on <paramref name="map"/>, once the HQs and Deposits are there.</summary>
    private void StandExchange(GeneratedMap map)
    {
        if (Mode.Economy is not EconomyRecord economy)
        {
            return;
        }

        List<NavFootprint> taken = [.. _buildings.Select(building => building.NavFootprint), .. _deposits.Select(FootprintOf), .. map.Reserved.Select(place => place.Footprint)];
        if (Exchange.FindSpot(map.Terrain, map.Obstacles, economy.ExchangeRoom, Settings.RampBuildClearance, taken) is Vector3 spot)
        {
            _exchange = new Exchange(AllocateId(), spot, new Vector2(economy.ExchangeCells * BuildGrid.CellSize));
            Pathfinder.SetFootprint(_exchange.Id, _exchange.NavFootprint);
        }
    }

    /// <summary>How much of each Good on the Market the Stockpile of <paramref name="side"/> holds: what the mode gives every Side, and more for each finished Warehouse.</summary>
    public int RoomOf(SideId side)
    {
        int room = Mode.Economy?.StockpileRoom ?? 0;
        foreach (BuildingState building in DropOffs)
        {
            if (building.Side == side && IsStore(building))
            {
                room += Definitions.GetBuilding(building.Definition).StockpileRoom;
            }
        }

        return room;
    }

    /// <summary>Puts a trade on the ticker when it is large enough.</summary>
    /// <param name="isByHand">Whether a player asked for it, who may have somebody else do it (<see cref="HideTrades"/>).</param>
    private void Report(SideId side, DefinitionId good, int amount, bool isPurchase, bool isByHand = false)
    {
        if (amount < Mode.Economy!.LargeTrade)
        {
            return;
        }

        GoodTraded trade = new(_tick, side, good, amount, isPurchase);
        if (isByHand)
        {
            ReportByHand(trade);
        }
        else
        {
            _ticker!.Add(trade);
        }
    }

    private OrderOutcome SubmitTrade(SideId issuer, MatchOrder order, OrderTag tag)
    {
        Credits before = BooksOf(issuer)?.Credits ?? default;
        OrderRejection rejection = order.Value < 1 ? OrderRejection.InvalidOrder
            : order.Definition is not DefinitionId good || _market?.Trades(good) != true ? OrderRejection.NotOnMarket
            : order.Kind == MatchOrderKind.BuyGood ? BuyByHand(issuer, _market, good, order.Value, order.Price)
            : order.Value > Goods.Available(issuer, GoodsContext.SideWide, good) ? OrderRejection.NotEnoughGoods
            : EarnedBy(issuer, good, order.Value) < order.Price ? OrderRejection.PriceChanged
            : Sell(issuer, _market, good, order.Value, isByHand: true);
        return OrderOutcome.Of(tag, order.Kind, rejection) with { Sum = SumSince(issuer, before) };
    }

    /// <summary>By how much the Credits of <paramref name="side"/> changed since it had <paramref name="before"/>.</summary>
    private Credits SumSince(SideId side, Credits before) => BooksOf(side) is not SideBooks books ? default : books.Credits > before ? books.Credits - before : before - books.Credits;

    /// <summary>Buys for no more than <paramref name="most"/> in all, 0 for whatever it costs: who saw another price, true or not, is asked again.</summary>
    private OrderRejection BuyByHand(SideId side, Market market, DefinitionId good, int amount, Credits most) =>
        most > default(Credits) && amount <= market.ShelfOf(good) && PriceToBuy(side, market, good, amount) > most ? OrderRejection.PriceChanged : Buy(side, market, good, amount, isByHand: true);

    /// <summary>What <paramref name="side"/> pays for <paramref name="amount"/> of <paramref name="good"/>, with what its cards change about that.</summary>
    private Credits PriceToBuy(SideId side, Market market, DefinitionId good, int amount) => Lowered(market.CostOf(good, amount), CostPerMilleOf(side, LoweredCost.Purchases));

    private OrderRejection Buy(SideId side, Market market, DefinitionId good, int amount, bool isByHand = false)
    {
        if (amount > market.ShelfOf(good))
        {
            return OrderRejection.ShelfTooEmpty;
        }

        if (amount > RoomOf(side) - Goods.Available(side, GoodsContext.SideWide, good))
        {
            return OrderRejection.StockpileFull;
        }

        Credits cost = PriceToBuy(side, market, good, amount);
        OrderRejection rejection = Pay(side, cost);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        NoteBought(side, good, amount, cost, market.IsMoved(good) || cost < market.CostOf(good, amount));
        market.Take(good, amount);
        Report(side, good, amount, isPurchase: true, isByHand);
        Goods.Deposit(side, GoodsContext.SideWide, good, amount);
        return OrderRejection.None;
    }

    private OrderRejection Sell(SideId side, Market market, DefinitionId good, int amount, bool isByHand = false)
    {
        // Before the price, which is counted piece by piece.
        if (amount > Goods.Available(side, GoodsContext.SideWide, good))
        {
            return OrderRejection.NotEnoughGoods;
        }

        NoteUsed(side, good);
        int bought = SimMath.Min(amount, BoughtOf(side, good));
        Credits earned = PriceOfSale(side, good, amount, out int late);
        if (!Goods.TryCharge(side, GoodsContext.SideWide, good, amount))
        {
            return OrderRejection.NotEnoughGoods;
        }

        market.Put(good, amount - late);
        _sales?.Of(good)!.Sell(side, TeamAround(side), bought);
        if (late > 0)
        {
            _sales!.Late.Add(new LateSale(good, late, _tick + TicksOf(DelayOf(side))));
        }

        BooksOf(side)!.ReceiveForGoods(earned - BrandShareOf(side, good, earned, isPaid: true));
        Report(side, good, amount, isPurchase: false, isByHand);
        TellEventOfSale(side, good);
        return OrderRejection.None;
    }

    /// <summary>
    /// Settles the economy for this tick, after its Orders and its production. In order: contracts and loans that are due are settled; the Trader takes a bill; the Auction House sells its lot and opens the next, then licences are paid; what was sold for later reaches its Shelf; every Side
    /// sells what its Stockpile has no room for; the automatic lines trade; trades over the fence that can't go on end; at a settlement every Side pays its Upkeep, then every
    /// Side the interest on its Debt, then its dividends to the rivals who hold its Shares; the Shelves drift and the prices are remembered; the Worth of every Side is counted; Final Calls run out and the Closing Bell rings; the Back Market fills its stall; a shock ends, hits or is announced; cards that are over go. Sides go in Seat order, Goods in their authored order.
    /// </summary>
    private void TickEconomy()
    {
        if (_market is not Market market)
        {
            return;
        }

        TickContracts();
        TickBrokerage();
        TickTraders();
        TickAuctions();
        TickLicences();
        LandLateSales(market);
        TickBoughtGoods();
        foreach (SideId side in _sides)
        {
            SellWhatDoesNotFit(side, market);
        }

        TickMarketLines(market);
        TickFences();

        // This tick is the last of its settlement when the next one starts a new count.
        if ((_tick + 1) % TicksPerSettlement == 0)
        {
            // One Seat later each time, as with the lines: the first buys off the fullest Shelf.
            long first = _tick / TicksPerSettlement;
            for (int i = 0; i < _sides.Count; i++)
            {
                PayUpkeep(_sides[(int)((first + i) % _sides.Count)], market);
            }

            PayTolls();
            ChargeInterest();
            PayDividends();
            foreach (SideBooks books in _books)
            {
                books.ShowAtSettlement();
            }
        }

        TickBoughtGoods();
        market.Drift(TicksPerSettlement);
        _priceHistory!.Tick(_tick + 1, market);
        TickWorths();
        TickBuyouts();
        TickBackMarket();
        TickShocks();
        TickCards();
    }

    private void SellWhatDoesNotFit(SideId side, Market market)
    {
        int room = RoomOf(side);
        foreach (GoodRecord good in market.Goods)
        {
            int over = Goods.Available(side, GoodsContext.SideWide, good.Id) - room;
            if (over > 0)
            {
                Sell(side, market, good.Id, over);
            }
        }
    }

    /// <summary>
    /// Takes the Upkeep of a Side out of its Stockpile and buys what is missing at today's price, whether or not it has the Credits:
    /// it goes below zero when it must. What the Exchange lacks too comes from outside (<see cref="Market.Take"/>). Where Debt has a limit it buys only
    /// what doesn't take it past that, and goes without the rest: an empty Shelf is so dear that a poor Side would sink without end.
    /// </summary>
    private void PayUpkeep(SideId side, Market market)
    {
        if (IsOutOfPlay(side))
        {
            return;
        }

        foreach (GoodAmount due in UpkeepOf(side))
        {
            int stored = SimMath.Min(due.Amount, Goods.Available(side, GoodsContext.SideWide, due.Good));
            Goods.TryCharge(side, GoodsContext.SideWide, due.Good, stored);
            int bought = AffordableUpkeep(side, market, due.Good, due.Amount - stored);
            BooksOf(side)!.Owe(market.Take(due.Good, bought));
            Report(side, due.Good, bought, isPurchase: true);
        }
    }

    /// <summary>How many of <paramref name="amount"/> <paramref name="good"/> <paramref name="side"/> can buy within its Debt limit; all of them in a mode without Debt.</summary>
    private int AffordableUpkeep(SideId side, Market market, DefinitionId good, int amount)
    {
        if (Mode.Economy?.Debt == null || amount == 0)
        {
            return amount;
        }

        Credits room = SpendableOf(side) + DebtLimitOf(OwnerOf(side));
        while (amount > 0 && market.CostOf(good, amount) > room)
        {
            amount--;
        }

        return amount;
    }

    /// <summary>The Shelves, then every Side's books in Seat order, then their lines and Shares, the Final Calls and buyouts, the ticker, the past prices, what buildings keep and the trades over the fence, the contracts, and the landings, the Trader and who races to it, and the brokers' desks, the cards in play, the Back Market, the Auction House, sales that are on their way, folded buildings, and the shocks. Nothing at all in a mode without an economy, so its hashes don't know of it.</summary>
    private void WalkEconomy(IStateWalker walker)
    {
        _market?.Walk(walker);
        foreach (SideBooks books in _books)
        {
            books.Walk(walker);
            if (PartnerRules != null)
            {
                books.WalkPartners(walker);
            }
        }

        WalkLand(walker);
        WalkMarketLines(walker);
        WalkShares(walker);
        WalkBuyouts(walker);
        _ticker?.Walk(walker);
        _priceHistory?.Walk(walker);
        WalkWorks(walker);
        WalkContracts(walker);
        WalkTraders(walker);
        WalkBrokerage(walker);

        // What Schemes do to prices is worked out from the cards, so those come first.
        WalkCards(walker);
        WalkSchemes(walker);
        WalkPatents(walker);
        WalkLateSales(walker);
        WalkFolds(walker);
        WalkShocks(walker);
    }
}
