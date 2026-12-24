using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Production;

/// <summary>Walks shared by the factory states.</summary>
internal static class ProductionWalks
{
    public static void Walk(IStateWalker walker, ref GoodAmounts amounts)
    {
        int count = amounts.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            var read = new GoodAmount[count];
            for (int i = 0; i < count; i++)
            {
                WalkEntry(walker, ref read[i]);
            }

            amounts = [.. read];
            return;
        }

        foreach (GoodAmount amount in amounts)
        {
            GoodAmount entry = amount;
            WalkEntry(walker, ref entry);
        }
    }

    private static void WalkEntry(IStateWalker walker, ref GoodAmount entry)
    {
        DefinitionId good = entry.Good;
        int amount = entry.Amount;
        walker.Walk(ref good);
        walker.Walk(ref amount);
        entry = new GoodAmount(good, amount);
    }
}
