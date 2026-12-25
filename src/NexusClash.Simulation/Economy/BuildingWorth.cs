using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Economy;

/// <summary>What a building counts for by the rules of a Match mode: pure sums over definitions, for the match and for screens.</summary>
public static class BuildingWorth
{
    /// <summary>What <paramref name="goods"/> cost when the Market is at rest; a Good that isn't traded counts for nothing.</summary>
    public static Credits NormalPriceOf(MatchDefinitions definitions, GoodAmounts goods)
    {
        System.ArgumentNullException.ThrowIfNull(definitions);
        Credits price = default;
        foreach (GoodAmount amount in goods)
        {
            price += Credits.Of(definitions.GetGood(amount.Good).Price) * amount.Amount;
        }

        return price;
    }

    /// <summary>What <paramref name="building"/> cost at normal prices, with what making it Bigger took if it <paramref name="isEnlarged"/>.</summary>
    public static Credits CostOf(MatchDefinitions definitions, EconomyRecord economy, BuildingRecord building, bool isEnlarged)
    {
        System.ArgumentNullException.ThrowIfNull(economy);
        System.ArgumentNullException.ThrowIfNull(building);
        return NormalPriceOf(definitions, building.Cost) + Credits.Of(building.Credits)
            + (isEnlarged && economy.Bigger is BiggerRecord bigger ? NormalPriceOf(definitions, bigger.GoodsFor(building)) : default);
    }

    /// <summary>What <paramref name="building"/> adds to the Worth of whoever has it, with its Claim; null in a mode without Worth. It is also the most a rival may pay for it.</summary>
    public static Credits? Of(MatchDefinitions definitions, EconomyRecord economy, BuildingRecord building, bool isEnlarged)
    {
        System.ArgumentNullException.ThrowIfNull(economy);
        System.ArgumentNullException.ThrowIfNull(building);
        return economy.Worth is not WorthRecord rules ? null
            : new Credits(CostOf(definitions, economy, building, isEnlarged).Hundredths * rules.BuildingSharePerMille / 1000)
                + (building.NeedsClaim ? Credits.Of(rules.ClaimCredits) : default);
    }
}
