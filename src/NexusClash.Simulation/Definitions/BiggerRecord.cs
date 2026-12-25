using System.Collections.Generic;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>What it takes to make a building Bigger in a Match mode, once for each building, and what that does.</summary>
public sealed record BiggerRecord
{
    /// <summary>What its input and output are multiplied by.</summary>
    public int Times { get; init; }

    /// <summary>The Credits it costs, the same for every building.</summary>
    public int Credits { get; init; }

    /// <summary>The Goods it costs, as a share of what the building itself cost, in thousandths.</summary>
    public int CostPerMille { get; init; }

    /// <summary>How long the building is closed for it, in seconds.</summary>
    public int Seconds { get; init; }

    /// <summary>The Goods it costs for <paramref name="building"/>, each rounded down.</summary>
    public GoodAmounts GoodsFor(BuildingRecord building)
    {
        System.ArgumentNullException.ThrowIfNull(building);
        List<GoodAmount> cost = new(building.Cost.Count);
        foreach (GoodAmount amount in building.Cost)
        {
            cost.Add(amount with { Amount = (int)((long)amount.Amount * CostPerMille / 1000) });
        }

        return [.. cost];
    }
}
