using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Worth of every Side, in a Match mode that has it (<see cref="WorthRecord"/>). All of them are counted at once at a fixed pace and
/// kept until the next time, so that everybody sees the same number and nothing counts a base again for each viewer.
/// What a Side may still spend is counted when it is asked (<see cref="DebtLimitOf"/>).
/// </summary>
public sealed partial class Match
{
    /// <summary>What <paramref name="side"/> was worth at the last update; null in a mode without Worth, and for a Branch, whose owner is worth more for it.</summary>
    public WorthBreakdown? WorthOf(SideId side) => Mode.Economy?.Worth == null || IsBranch(side) ? null : BooksOf(side)?.Worth;

    /// <summary>Counts what every Side is worth now.</summary>
    private void UpdateWorths()
    {
        if (Mode.Economy?.Worth is not WorthRecord rules)
        {
            return;
        }

        foreach (SideBooks books in _books)
        {
            books.Worth = IsBranch(books.Side) ? default : CountWorth(books, rules, []);
            books.WorthAlone = PartnerRules == null || IsBranch(books.Side) ? default : CountWorthAlone(books, rules);
        }
    }

    private void TickWorths()
    {
        if (Mode.Economy?.Worth is WorthRecord rules && (_tick + 1) % (rules.UpdateSeconds * TickRate.TicksPerSecond) == 0)
        {
            UpdateWorths();
        }
    }

    /// <summary>What a Side is worth with all its Branches by <paramref name="rules"/> once <paramref name="gone"/> has left its Stockpile.</summary>
    private WorthBreakdown CountWorth(SideBooks books, WorthRecord rules, GoodAmounts gone)
    {
        SideId side = books.Side;
        long cost = 0;
        foreach (BuildingState building in _buildings)
        {
            if (OwnerOf(building.Side) == side && building.IsAlive)
            {
                cost += CostOf(building).Hundredths;
            }
        }

        Credits loan = LoanValueOf(side, gone);
        Credits owed = new(SimMath.Max(0, -loan.Hundredths));
        return new WorthBreakdown(
            books.Credits + books.Debt + loan + owed,
            SaleValueOf(side, gone),
            Credits.Of(rules.ClaimCredits) * ClaimsInUseOf(side),
            new Credits(cost * rules.BuildingSharePerMille / 1000),
            books.Debt,
            (books.Debt * rules.DebtFactor) + owed);
    }

    /// <summary>What <paramref name="building"/> cost at normal prices, with what making it Bigger took.</summary>
    private Credits CostOf(BuildingState building)
    {
        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        return NormalPriceOf(record.Cost) + NormalPriceOf(PaidToEnlarge(building)) + Credits.Of(record.Credits);
    }

    /// <summary>
    /// What the Goods of <paramref name="side"/> and its Branches, without <paramref name="gone"/>, would bring if it sold them all now. Each Good's price times its number would be more, but
    /// then a Side that empties a Shelf on Debt would be worth more for it, and could borrow more to go on.
    /// </summary>
    private Credits SaleValueOf(SideId side, GoodAmounts gone)
    {
        Credits value = default;
        foreach (GoodRecord good in _market!.Goods)
        {
            int stored = 0;
            foreach (SideId each in _sides)
            {
                stored += OwnerOf(each) == side ? Goods.Available(each, GoodsContext.SideWide, good.Id) : 0;
            }

            value += _market.EarnedBy(good.Id, SimMath.Max(0, stored - gone[good.Id] - OwedBy(side, good.Id)));
        }

        return value;
    }

    /// <summary>What <paramref name="goods"/> cost when the Market is at rest; a Good that isn't traded counts for nothing.</summary>
    private Credits NormalPriceOf(GoodAmounts goods)
    {
        Credits price = default;
        foreach (GoodAmount amount in goods)
        {
            price += Credits.Of(Definitions.GetGood(amount.Good).Price) * amount.Amount;
        }

        return price;
    }
}
