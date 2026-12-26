using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Colonies;

public sealed class LastingColonyTests(ITestOutputHelper output)
{
    [Theory]
    [Trait("Category", "Soak")]
    [InlineData("forest_world", false)]
    [InlineData("mineral_planet", false)]
    [InlineData("forest_world", true)]
    [InlineData("mineral_planet", true)]
    public void Try(string world, bool town)
    {
        DefinitionId id = new(world);
        StagedMatch staged = (town ? RunningColony.Town(id) : RunningColony.Small(id)).Build();
        Match match = staged.Match;
        LocalStores stores = match.Stores!;
        long[] before = new long[stores.Goods.Count];
        for (int m = 0; m < 60; m++)
        {
            staged.RunFor(60f, _ => Assert.Null(match.FindGoodsError()));
            if (m % 5 != 4) continue;
            List<string> made = [];
            for (int g = 0; g < before.Length; g++)
            {
                long now = stores.Ledger[GoodsFlow.Deposited, g];
                if (now != before[g]) made.Add($"{stores.Goods[g]} {now - before[g]}");
                before[g] = now;
            }
            output.WriteLine($"== {m + 1} made {string.Join(", ", made)}");
            foreach (var b in match.Buildings.Where(b => match.WhyStopped(b) != null))
                output.WriteLine($"   {b.Side} {b.Definition}{b.Id}: {string.Join(" < ", match.WhyStopped(b)!.Steps.Select(s => $"{s.Kind} {(match.TryGetBuilding(s.At, out var at) ? at.Definition : default)} {s.Good} {s.Amount}"))}");
            foreach (var b in match.Buildings.Where(b => stores.At(b.Id)?.Depot != null))
                output.WriteLine($"   {b.Side} {b.Definition}: {stores.HeldIn(stores.At(b.Id)!.Depot!)}");
            output.WriteLine("   carts " + string.Join(", ", match.Fleet!.Carts.GroupBy(c => (c.Side, c.Activity)).Select(g => $"{g.Count()} {g.Key}")) + " flat " + match.Units.Count(u => u.IsFlat));
        }
    }
}
