using System;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Shares of every Side, in a Match mode that has them (<see cref="ShareRecord"/>). Their price follows the Worth everybody sees, which is
/// new once a second. An open Share costs the plain price. One that somebody holds costs more, and the holder can't refuse. At a settlement a Side pays the rivals who hold
/// its Shares a part of its sales. <see cref="SideShares"/> says who holds what.
/// </summary>
public sealed partial class Match
{
    /// <summary>Every Side's Shares, in Seat order; empty in a mode without them.</summary>
    private SideShares[] _shares = [];

    /// <summary>The Shares of <paramref name="side"/>; null in a mode without them.</summary>
    public SideShares? SharesOf(SideId side) => Array.Find(_shares, shares => shares.Side == side);

    /// <summary>What a Share of <paramref name="side"/> costs and brings now; null in a mode without Shares. For <paramref name="trader"/> when it is the Side itself or its partner that may differ.</summary>
    public SharePrices? SharePricesOf(SideId side, SideId? trader = null) => SharePricesOf(side, trader, SharePricePerMilleOf(side));

    private SharePrices? SharePricesOf(SideId side, SideId? trader, int perMille) =>
        SharesOf(side) is SideShares shares
            ? SharePrices.Of(Mode.Economy!.Shares!, HeldSharePricePerMille, WorthForTrade(side, trader, isPurchase: true), WorthForTrade(side, trader, isPurchase: false), shares.Open, perMille, SalePerMilleOf(shares, trader, perMille))
            : null;

    /// <summary>
    /// What a Share <paramref name="seller"/> puts back brings, in thousandths of the plain price, while cards make it <paramref name="perMille"/>. One that was bought cheaply because of a card brings no more than
    /// the part that was paid then: growth of the Side earns something, a rumour alone doesn't.
    /// </summary>
    private static int SalePerMilleOf(SideShares shares, SideId? seller, int perMille)
    {
        const int Plain = 1000;
        int bought = shares.BoughtPerMilleOf(seller);
        return perMille < Plain ? SimMath.Min(bought, perMille) : perMille * bought / Plain;
    }

    /// <summary>
    /// What <paramref name="buyer"/> pays for a Share of <paramref name="side"/> that <paramref name="holder"/> has, null for an open one: more when a card of the holder's makes it dearer.
    /// Who takes one from a gentleman, which <see cref="SideId.Neutral"/> stands for, pays what any held one costs, or the price would tell whose it is.
    /// </summary>
    public Credits? SharePriceOf(SideId side, SideId? holder, SideId? buyer = null) => SharePricesOf(side, buyer) is not SharePrices prices ? null
        : holder is not SideId from ? prices.Open
        : prices.HeldAt(HeldShareRaiseOf(from));

    /// <summary>What a Share <paramref name="holder"/> has costs whoever takes it, in thousandths of what any held one does. Those of several cards are multiplied.</summary>
    private int HeldShareRaiseOf(SideId holder)
    {
        int perMille = 1000;
        foreach (RaiseHeldSharePrice raise in EffectsFor<RaiseHeldSharePrice>(holder))
        {
            perMille = perMille * raise.PerMille / 1000;
        }

        return perMille;
    }

    /// <summary>What a Share that somebody holds costs now, as a share of the plain price, in thousandths: less late in the match. 0 in a mode without Shares.</summary>
    public int HeldSharePricePerMille => Mode.Economy?.Shares is ShareRecord rules ? HeldPriceAt(rules, _tick) : 0;

    private static int HeldPriceAt(ShareRecord rules, long tick)
    {
        int price = rules.HeldPricePerMille;
        foreach (LateSharePriceRecord late in rules.LatePrices)
        {
            price = tick >= (long)late.FromSeconds * TickRate.TicksPerSecond ? late.HeldPricePerMille : price;
        }

        return price;
    }

    /// <summary>How many ticks <paramref name="buyer"/> still has to wait before it can buy a Share of <paramref name="side"/>.</summary>
    public int ShareWaitOf(SideId buyer, SideId side) =>
        SharesOf(side) is SideShares shares ? (int)SimMath.Max(0, shares.NextPurchaseOf(SeatOf(buyer)) - _tick) : 0;

    private void OpenShares()
    {
        if (Mode.Economy?.Shares is ShareRecord rules)
        {
            _shares = new SideShares[_sides.Count];
            for (int i = 0; i < _shares.Length; i++)
            {
                _shares[i] = new SideShares(_sides[i], rules.OpeningOwn, _sides.Count);
            }
        }
    }

    private int SeatOf(SideId side)
    {
        for (int i = 0; i < _sides.Count; i++)
        {
            if (_sides[i] == side)
            {
                return i;
            }
        }

        throw new ArgumentException($"{side} doesn't play in this match.", nameof(side));
    }

    /// <summary>Nobody trades in the Shares of a Branch, which its owner has all of, or of a Defeated Side: neither is worth anything.</summary>
    private OrderOutcome SubmitShareTrade(SideId issuer, MatchOrder order, OrderTag tag)
    {
        Credits before = BooksOf(issuer)?.Credits ?? default;
        OrderRejection rejection = SharesOf(order.ShareOf) is not SideShares shares || IsDefeated(shares.Side) ? OrderRejection.InvalidOrder
            : IsShareTradeClosed(shares.Side) ? OrderRejection.SharesClosed
            : order.Kind == MatchOrderKind.BuyShare ? BuyShare(issuer, shares, order.ShareHolder, order.Price)
            : SellShare(issuer, shares, order.Price);
        return OrderOutcome.Of(tag, order.Kind, rejection) with { Sum = SumSince(issuer, before) };
    }

    /// <summary>
    /// <paramref name="buyer"/> buys one of <paramref name="shares"/> from <paramref name="holder"/>, null for an open one, at the price of now. That may be less
    /// than the <paramref name="most"/> it agreed to, but not more: the price moves every second, so asking for the very price the buyer saw would refuse most Orders of a Guest.
    /// </summary>
    private OrderRejection BuyShare(SideId buyer, SideShares shares, SideId? holder, Credits most)
    {
        if (holder == buyer)
        {
            return OrderRejection.InvalidOrder;
        }

        // The buyer names whom it sees, which may be a gentleman. One it names rightly by a guess is nobody it could know of.
        bool isFromDisguised = holder == SideId.Neutral;
        if (holder is SideId named ? (holder = shares.FindHolder(named, buyer)) == null : shares.Open == 0)
        {
            return OrderRejection.ShareNotHeld;
        }

        if (ShareWaitOf(buyer, shares.Side) > 0)
        {
            return OrderRejection.ShareWait;
        }

        Credits price = SharePriceOf(shares.Side, isFromDisguised ? SideId.Neutral : holder, buyer)!.Value;
        if (price > most)
        {
            return OrderRejection.PriceChanged;
        }

        OrderRejection rejection = Pay(buyer, price);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        // One that somebody held may still have cost all of its plain price, or more.
        Credits plain = SharePricesOf(shares.Side, buyer, 1000)!.Value.Open;
        int boughtPerMille = SharePricePerMilleOf(shares.Side) < 1000 ? (int)SimMath.Min(1000L, price.Hundredths * 1000 / plain.Hundredths) : 1000;
        ShareRecord rules = Mode.Economy!.Shares!;
        if (holder is SideId seller)
        {
            BooksOf(seller)!.Receive(new Credits(price.Hundredths * rules.HolderPerMille / 1000));
        }

        bool isDisguised = HidesTrades(buyer);
        shares.TryPass(holder, buyer, fromDisguised: isFromDisguised, isDisguised, boughtPerMille);
        shares.HoldBack(SeatOf(buyer), _tick + (rules.WaitSeconds * TickRate.TicksPerSecond));
        _ticker!.Add(new ShareTraded(_tick, buyer, shares.Side, holder, IsPurchase: true) { IsDisguised = isDisguised, IsFromDisguised = isFromDisguised });
        if (isDisguised)
        {
            CountHiddenTrade(buyer);
        }

        CheckFinalCalls(buyer);
        return OrderRejection.None;
    }

    /// <summary><paramref name="seller"/> puts one of <paramref name="shares"/> back on the open pile, for no less than <paramref name="least"/>.
    /// What a card adds to the usual price, the Side itself pays: one that lifts its own Shares can't make Credits out of nothing with them, alone or with others.</summary>
    private OrderRejection SellShare(SideId seller, SideShares shares, Credits least)
    {
        if (shares.HeldBy(seller) == 0)
        {
            return OrderRejection.ShareNotHeld;
        }

        Credits price = SharePricesOf(shares.Side, seller)!.Value.Sale;
        if (price < least)
        {
            return OrderRejection.PriceChanged;
        }

        Credits usual = SharePricesOf(shares.Side, seller, SimMath.Min(1000, SharePricePerMilleOf(shares.Side)))!.Value.Sale;
        BooksOf(seller)!.Receive(usual);
        PassCredits(BooksOf(shares.Side)!, BooksOf(seller)!, price - usual);
        shares.TryPass(seller, null);
        _ticker!.Add(new ShareTraded(_tick, seller, shares.Side, From: null, IsPurchase: false) { IsDisguised = HidesTrades(seller) });
        if (HidesTrades(seller))
        {
            CountHiddenTrade(seller);
        }

        CheckFinalCalls();
        return OrderRejection.None;
    }

    /// <summary>
    /// Every Side, in Seat order, pays each rival that holds Shares of it a part of what it got for Goods since the last settlement, whether or not it has the Credits.
    /// Its own Shares and those of its partners pay nothing.
    /// </summary>
    private void PayDividends()
    {
        foreach (SideBooks books in _books)
        {
            Credits sales = books.TakeSales();
            if (SharesOf(books.Side) is not SideShares shares || IsDefeated(books.Side))
            {
                continue;
            }

            foreach (SideBooks holder in _books)
            {
                if (AreAllies(holder.Side, books.Side) || IsDefeated(holder.Side))
                {
                    continue;
                }

                var dividend = new Credits(sales.Hundredths * Mode.Economy!.Shares!.DividendPerMille * shares.HeldBy(holder.Side) / 1000);
                books.Owe(dividend);
                holder.Receive(dividend);
            }
        }
    }

    private void WalkShares(IStateWalker walker)
    {
        foreach (SideShares shares in _shares)
        {
            shares.Walk(walker);
        }
    }
}
