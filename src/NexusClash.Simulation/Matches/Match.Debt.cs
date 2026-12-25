using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Debt, in a Match mode that allows it (<see cref="DebtRecord"/>). Whatever a player buys by hand goes through <see cref="Pay"/>, which
/// lends up to a share of what the Side owns. Lines never borrow. Interest and Upkeep stop at the limit. Freight, dividends and penalties are always paid, and may go past it, as may a Side whose Goods get cheaper.
/// </summary>
public sealed partial class Match
{
    /// <summary>What the views since the last step were told; no part of the state.</summary>
    private readonly Dictionary<SideId, Credits> _shownDebtLimits = [];

    /// <summary>How far below zero <paramref name="side"/> may go by buying now; zero in a mode without Debt.</summary>
    public Credits DebtLimitOf(SideId side) => DebtLimitOf(side, []);

    /// <summary>
    /// <see cref="DebtLimitOf(SideId)"/> for the views of one tick, which share one count: nothing changes between two steps. Within a step it is counted anew.
    /// </summary>
    internal Credits DebtLimitToShow(SideId side)
    {
        if (_inStep)
        {
            return DebtLimitOf(side);
        }

        if (!_shownDebtLimits.TryGetValue(side, out Credits limit))
        {
            limit = DebtLimitOf(side);
            _shownDebtLimits.Add(side, limit);
        }

        return limit;
    }

    /// <summary>The Debt limit of <paramref name="side"/> once <paramref name="gone"/> has left its Stockpile.</summary>
    private Credits DebtLimitOf(SideId side, GoodAmounts gone)
    {
        if (Mode.Economy is not { Worth: WorthRecord worth, Debt: DebtRecord debt } || BooksOf(side) is not SideBooks books)
        {
            return default;
        }

        return new Credits(CountWorth(books, worth, gone).Property.Hundredths * debt.LimitPerMille / 1000);
    }

    /// <summary>True when <paramref name="books"/> owe all their Side may, or more.</summary>
    private bool IsAtDebtLimit(SideBooks books) => Mode.Economy?.Debt != null && books.Debt > default(Credits) && books.Debt >= DebtLimitOf(books.Side);

    /// <summary>
    /// Pays for something <paramref name="side"/> buys by hand, on Debt when it must, or refuses and changes nothing. What it buys doesn't count towards the limit
    /// before it has it, and <paramref name="goods"/> that go as part of the price no longer do.
    /// </summary>
    private OrderRejection Pay(SideId side, Credits cost, GoodAmounts goods = default)
    {
        OrderRejection rejection = CheckPay(side, cost, goods);
        if (rejection == OrderRejection.None && cost > default(Credits))
        {
            BooksOf(side)!.Owe(cost);
        }

        return rejection;
    }

    /// <summary>What <see cref="Pay"/> would answer, without paying.</summary>
    private OrderRejection CheckPay(SideId side, Credits cost, GoodAmounts goods = default)
    {
        if (cost <= default(Credits))
        {
            return OrderRejection.None;
        }

        Credits has = BooksOf(side)!.Credits;
        return cost <= has ? OrderRejection.None
            : Mode.Economy?.Debt == null ? OrderRejection.NotEnoughCredits
            : cost > has + DebtLimitOf(side, goods) ? OrderRejection.DebtLimitReached
            : OrderRejection.None;
    }

    /// <summary>Every Side in Debt owes a share of it on top, in Seat order, but never so much that this alone takes it past its limit.</summary>
    private void ChargeInterest()
    {
        if (Mode.Economy?.Debt is not DebtRecord rules)
        {
            return;
        }

        foreach (SideBooks books in _books)
        {
            if (books.Debt == default || IsOutOfPlay(books.Side))
            {
                continue;
            }

            Credits limit = DebtLimitOf(books.Side);
            Credits interest = InterestOn(books.Debt);

            // Interest on what nobody may know of would tell of it.
            if (books.HeldBack > default(Credits))
            {
                books.HoldBack(interest - InterestOn(books.DebtInPublic));
            }

            books.Owe(interest);

            Credits InterestOn(Credits debt) =>
                new(SimMath.Clamp(Lowered(debt, CostPerMilleOf(books.Side, LoweredCost.Interest)).Hundredths * rules.InterestPerMille / 1000, 0, SimMath.Max(0, (limit - debt).Hundredths)));
        }
    }

    /// <summary>Sells part of <paramref name="goods"/>, which just came in at <paramref name="side"/>, from its Stockpile when it, or the owner of a Branch, is at its Debt limit: one in <see cref="DebtRecord.SaleOneIn"/> of each Good, counted on from load to load.</summary>
    private void SellForDebt(SideId side, SideBooks books, GoodAmounts goods)
    {
        if (!IsAtDebtLimit(books))
        {
            return;
        }

        int saleOneIn = Mode.Economy!.Debt!.SaleOneIn;
        for (int i = 0; i < _market!.Goods.Count; i++)
        {
            DefinitionId good = _market.Goods[i].Id;
            int sold = goods[good] > 0 ? books.TakeForDebtSale(i, goods[good], saleOneIn) : 0;
            if (sold > 0)
            {
                Sell(side, _market, good, sold);
            }
        }
    }
}
