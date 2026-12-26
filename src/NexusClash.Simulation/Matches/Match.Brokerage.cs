using System;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Broker's Office of a mode that has one (<see cref="BrokerageRecord"/>). A Side with a finished one reads the names on the ticker
/// (the Observer decides that) and one rival's lines, and may borrow a Good from the Exchange. What it borrows goes to its
/// Stockpile like any other Good, so it can sell it and buy it back later. What is lent can't be bought, but still counts for the price: borrowing and returning cost nothing and may not move it. A loan outlives the building; a mode without a Broker's Office holds and walks none of this.
/// </summary>
public sealed partial class Match
{
    /// <summary>Every Side's desk, in Seat order; empty in a mode without a Broker's Office.</summary>
    private BrokerDesk[] _desks = [];

    /// <summary>What <paramref name="side"/> has going with its broker; null in a mode without a Broker's Office.</summary>
    public BrokerDesk? DeskOf(SideId side) => Array.Find(_desks, desk => desk.Side == side);

    /// <summary>True while <paramref name="side"/>, its owner or a Branch beside it has a finished Broker's Office.</summary>
    public bool HasBrokersOffice(SideId side) =>
        _desks.Length > 0 && _buildings.Exists(building => OwnerOf(building.Side) == OwnerOf(side) && building.IsAlive && building.IsOperational && Definitions.GetBuilding(building.Definition).IsBrokersOffice);

    /// <summary>True while a Side that the Seat of <paramref name="seat"/> gives Orders for has a finished Broker's Office. The Side it started with may be a rival's by now.</summary>
    internal bool KnowsNames(SideId seat) => Array.Exists(_desks, desk => Control.MayOrder(seat, desk.Side) && HasBrokersOffice(desk.Side));

    /// <summary>True while a Side that the Seat of <paramref name="seat"/> gives Orders for reads the lines of <paramref name="rival"/>.</summary>
    internal bool ReadsLinesOf(SideId seat, SideId rival) =>
        Array.Exists(_desks, desk => desk.Watched == rival && Control.MayOrder(seat, desk.Side) && HasBrokersOffice(desk.Side));

    private void OpenBrokerage() => _desks = Mode.Economy?.Brokerage == null ? [] : [.. _sides.Select(side => new BrokerDesk(side))];

    private OrderOutcome SubmitBrokerOrder(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = DeskOf(issuer) is not BrokerDesk desk ? OrderRejection.InvalidOrder
            : order.Kind == MatchOrderKind.ReturnLoan ? ReturnLoan(desk)
            : !HasBrokersOffice(issuer) ? OrderRejection.NeedsBrokersOffice
            : order.Kind == MatchOrderKind.BorrowGood ? Borrow(desk, order.Definition)
            : Watch(desk, (SideId)order.Value);
        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    private OrderRejection Watch(BrokerDesk desk, SideId rival)
    {
        if (!_sides.Contains(rival) || AreAllies(rival, desk.Side))
        {
            return OrderRejection.InvalidTarget;
        }

        desk.Watch(rival, _tick + ((long)Mode.Economy!.Brokerage!.WatchChangeSeconds * TickRate.TicksPerSecond));
        return OrderRejection.None;
    }

    private OrderRejection Borrow(BrokerDesk desk, DefinitionId? named)
    {
        BrokerageRecord rules = Mode.Economy!.Brokerage!;
        if (named is not DefinitionId good || !_market!.Trades(good))
        {
            return OrderRejection.NotOnMarket;
        }

        if (desk.Loan != null)
        {
            return OrderRejection.HasLoan;
        }

        if (rules.LoanAmount > _market.ShelfOf(good))
        {
            return OrderRejection.ShelfTooEmpty;
        }

        if (rules.LoanAmount > RoomOf(desk.Side) - Goods.Available(desk.Side, GoodsContext.SideWide, good))
        {
            return OrderRejection.StockpileFull;
        }

        Credits deposit = _market.CostOf(good, rules.LoanAmount);
        OrderRejection rejection = Pay(desk.Side, deposit);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        _market.Lend(good, rules.LoanAmount);
        NoteBought(desk.Side, good, rules.LoanAmount, deposit);
        Goods.Deposit(desk.Side, GoodsContext.SideWide, good, rules.LoanAmount);
        desk.Loan = new Loan(good, rules.LoanAmount, deposit, _tick + ((long)rules.ReturnSeconds * TickRate.TicksPerSecond));
        _ticker!.Add(new GoodBorrowed(_tick, desk.Side, good, rules.LoanAmount, desk.Loan.DueAt));
        return OrderRejection.None;
    }

    private OrderRejection ReturnLoan(BrokerDesk desk)
    {
        if (desk.Loan is not Loan loan)
        {
            return OrderRejection.NoLoan;
        }

        if (Goods.Available(desk.Side, GoodsContext.SideWide, loan.Good) < loan.Amount)
        {
            return OrderRejection.NotEnoughGoods;
        }

        SettleLoan(desk, loan);
        return OrderRejection.None;
    }

    /// <summary>
    /// Puts what <paramref name="loan"/> was for back on its Shelf and pays the deposit back. The match buys what the Side
    /// lacks at today's price, or the one without cards when that is higher, whether or not it has the Credits, and what the Exchange lacks too comes from outside (<see cref="Market.Take"/>).
    /// </summary>
    private void SettleLoan(BrokerDesk desk, Loan loan)
    {
        SideBooks books = BooksOf(desk.Side)!;
        int stored = SimMath.Min(loan.Amount, Goods.Available(desk.Side, GoodsContext.SideWide, loan.Good));
        int missing = loan.Amount - stored;
        books.Owe(MarkedPriceOf(desk.Side, loan.Good, stored));
        Goods.TryCharge(desk.Side, GoodsContext.SideWide, loan.Good, stored);
        Credits plain = PlainCostOf(loan.Good, missing);
        Credits cost = _market!.Take(loan.Good, missing);
        books.Owe(cost > plain ? cost : plain);
        _market.TakeBack(loan.Good, loan.Amount);
        books.Receive(loan.Deposit);
        Report(desk.Side, loan.Good, missing, isPurchase: true);
        desk.Loan = null;
    }

    /// <summary>
    /// What <paramref name="side"/> pays on top for <paramref name="amount"/> of <paramref name="good"/> it brings back from its Stockpile: what those that a card made cheap cost less than they do without it. Otherwise it could
    /// sell what it borrowed, make the Good cheap and earn by bringing back others.
    /// </summary>
    private Credits MarkedPriceOf(SideId side, DefinitionId good, int amount)
    {
        NoteUsed(side, good);
        (int marked, long cost) = _sales?.Of(good)?.BringBack(side, Goods.Available(side, GoodsContext.SideWide, good), amount) ?? default;
        return new Credits(SimMath.Max(0, PlainCostOf(good, marked).Hundredths - cost));
    }

    /// <summary>Settles the loans that are due, in Seat order, and turns the desks to the rivals they were waiting for.</summary>
    private void TickBrokerage()
    {
        foreach (BrokerDesk desk in _desks)
        {
            if (desk.Loan is Loan loan && loan.DueAt <= _tick)
            {
                SettleLoan(desk, loan);
            }

            if (desk.Watched != null && !HasBrokersOffice(desk.Side))
            {
                desk.StopWatching();
            }

            desk.Tick(_tick);
        }
    }

    /// <summary>
    /// What a loan adds to the Worth of <paramref name="side"/> once <paramref name="gone"/> has left its Stockpile, below zero when it takes off: the deposit it gets back,
    /// less what the borrowed Goods it no longer has would cost now. Those it has don't count as its own (<see cref="OwedBy"/>).
    /// </summary>
    private Credits LoanValueOf(SideId side, GoodAmounts gone)
    {
        if (DeskOf(side)?.Loan is not Loan loan)
        {
            return default;
        }

        int stored = SimMath.Max(0, Goods.Available(side, GoodsContext.SideWide, loan.Good) - gone[loan.Good]);
        return loan.Deposit - _market!.CostOf(loan.Good, SimMath.Max(0, loan.Amount - stored));
    }

    /// <summary>How many of <paramref name="good"/> in the Stockpile of <paramref name="side"/> are borrowed.</summary>
    private int OwedBy(SideId side, DefinitionId good) => DeskOf(side)?.Loan is Loan loan && loan.Good == good ? loan.Amount : 0;

    /// <summary>A Defeated Side reads nobody's lines and brings nothing back: the Exchange gets others for the deposit it keeps.</summary>
    private void CloseDeskOf(SideId side)
    {
        if (DeskOf(side) is BrokerDesk desk)
        {
            if (desk.Loan is Loan loan)
            {
                _market!.TakeBack(loan.Good, loan.Amount);
            }

            desk.Loan = null;
            desk.StopWatching();
        }
    }

    private void WalkBrokerage(IStateWalker walker)
    {
        foreach (BrokerDesk desk in _desks)
        {
            desk.Walk(walker);
        }
    }
}
