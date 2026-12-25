using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Roads;

/// <summary>What roads cost a Faction. The match and the preview under the cursor both ask here.</summary>
public static class RoadPrices
{
    /// <summary>What <paramref name="faction"/> may pay for a road of <paramref name="kind"/> with; none when it is free.</summary>
    public static ValueList<RoadPriceRecord> Of(RoadsRecord rules, FactionRecord faction, RoadKind kind)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(faction);
        return kind == RoadKind.Dirt && faction.Roads?.DirtPrice is RoadPriceRecord own ? [own] : rules.Of(kind).Prices;
    }

    /// <summary>
    /// The first price of <paramref name="kind"/> that <paramref name="canPay"/> says yes to for the free cells of <paramref name="draft"/>, by
    /// its number from 1, with the whole cost. When it can pay none, 0 and the first one's cost. <paramref name="roadAt"/> gives the road of a cell with what the Side has planned.
    /// </summary>
    public static (int Paid, GoodAmounts Cost) Choose(
        RoadsRecord rules, FactionRecord faction, RoadKind kind, IReadOnlyList<DraftCell> draft, Func<int, RoadCell> roadAt, Func<GoodAmounts, bool> canPay)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(roadAt);
        ArgumentNullException.ThrowIfNull(canPay);
        DraftCell[] free = [.. draft.Where(cell => cell.Answer == RoadAnswer.Free)];

        // A road across Rail-bed that lies there, or is paid for, costs only the crossing.
        int laid = free.Count(cell => cell.Becomes.Kind != roadAt(cell.Cell).Kind);
        GoodAmounts crossings = rules.Crossing.For(free.Count(cell => cell.Becomes.IsCrossing));
        ValueList<RoadPriceRecord> prices = Of(rules, faction, kind);
        if (prices.Count == 0)
        {
            return (canPay(crossings) ? 1 : 0, crossings);
        }

        for (int i = 0; i < prices.Count; i++)
        {
            GoodAmounts cost = [.. prices[i].For(laid), .. crossings];
            if (canPay(cost))
            {
                return (i + 1, cost);
            }
        }

        return (0, [.. prices[0].For(laid), .. crossings]);
    }
}
