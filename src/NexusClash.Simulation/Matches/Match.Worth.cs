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
    /// <summary>What <paramref name="side"/> was worth at the last update; null in a mode without Worth.</summary>
    public WorthBreakdown? WorthOf(SideId side) => Mode.Economy?.Worth == null ? null : BooksOf(side)?.Worth;

    /// <summary>Counts what every Side is worth now.</summary>
    private void UpdateWorths()
    {
        if (Mode.Economy?.Worth is not WorthRecord rules)
        {
            return;
        }

        foreach (SideBooks books in _books)
        {
            books.Worth = CountWorth(books, rules);
        }
    }

    private void TickWorths()
    {
        if (Mode.Economy?.Worth is WorthRecord rules && (_tick + 1) % (rules.UpdateSeconds * TickRate.TicksPerSecond) == 0)
        {
            UpdateWorths();
        }
    }

    private WorthBreakdown CountWorth(SideBooks books, WorthRecord rules)
    {
        SideId side = books.Side;
        Credits stock = default;
        foreach (GoodRecord good in _market!.Goods)
        {
            stock += _market.PriceOf(good.Id) * Goods.Available(side, GoodsContext.SideWide, good.Id);
        }

        long cost = 0;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsAlive)
            {
                cost += NormalPriceOf(Definitions.GetBuilding(building.Definition).Cost).Hundredths;
            }
        }

        return new WorthBreakdown(
            books.Credits + books.Debt,
            stock,
            Credits.Of(rules.ClaimCredits) * ClaimsInUseOf(side),
            new Credits(cost * rules.BuildingSharePerMille / 1000),
            books.Debt,
            books.Debt * rules.DebtFactor);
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
