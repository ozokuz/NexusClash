using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Buildings;

/// <summary>What a building costs whoever places it now. That is its record's cost, but for one that takes something in place of something else. The match and the build bar ask here.</summary>
public static class BuildBill
{
    /// <param name="held">What the Side has.</param>
    public static GoodAmounts For(BuildingRecord record, GoodAmounts held)
    {
        System.ArgumentNullException.ThrowIfNull(record);
        return record.KnowHow?.RockCharge is { Powders.Count: > 0 } charge ? [PowderFor(charge.Powders, held)] : record.Cost;
    }

    /// <summary>The first that the Side has enough of; if none, the one that it lacks the least of.</summary>
    private static GoodAmount PowderFor(IReadOnlyList<GoodAmount> powders, GoodAmounts held)
    {
        GoodAmount best = powders[0];
        foreach (GoodAmount powder in powders)
        {
            if (held[powder.Good] >= powder.Amount)
            {
                return powder;
            }

            best = (long)held[powder.Good] * best.Amount > (long)held[best.Good] * powder.Amount ? powder : best;
        }

        return best;
    }
}
