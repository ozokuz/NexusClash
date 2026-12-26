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
        Dictionary<EntityId, string> was = []; HashSet<EntityId> flat = [];
        for (int m = 0; m < 60; m++)
        {
            staged.RunFor(60f, _ =>
            {
                Assert.Null(match.FindGoodsError());
                foreach (var u in match.Units)
                {
                    if (u.Battery is not { } bat) continue;
                    bool isFlat = bat.IsFlat;
                    if (isFlat && flat.Add(u.Id))
                        output.WriteLine($"!! {match.Tick / 30} flat {u.Side} {u.Definition}{u.Id} at {u.Position} was {was.GetValueOrDefault(u.Id)}");
                    else if (!isFlat) { if (flat.Remove(u.Id)) output.WriteLine($"!! {match.Tick / 30} up again {u.Id}"); }
                    if (!isFlat && bat.PerMille < 250) 
                    {
                        string now = $"{bat.Phase} {bat.Trouble} st{bat.Station} pull {match.IsPuller(u.Id)} haul {match.IsHauler(u.Id)} {u.Gathering?.Phase} {u.Gathering?.Station} cargo {u.Gathering?.HasCargo} moving {u.Mover.IsMoving}";
                        string old = was.GetValueOrDefault(u.Id) ?? "";
                        if (!old.EndsWith(now)) was[u.Id] = (old.Length > 1200 ? old[^1000..] : old) + $"\n        {match.Tick / 30} {bat.PerMille} ({u.Position.X:0},{u.Position.Z:0}) " + now;
                    }
                    else if (!isFlat) was.Remove(u.Id);
                }
            });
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
            foreach (var c in match.Fleet!.Carts.Where(c => c.IsBroken))
                output.WriteLine($"   broken {c.Side} {c.Id} left {c.RepairLeft} puller {c.Puller} harn {c.IsHarnessed} at {c.Position} yard {match.YardToMendAt(c)?.Id} idle {string.Join(",", match.Units.Where(u => u.Side == c.Side && u.Gathering != null && match.IsUnitIdle(u.Id)).Select(u => $"{u.Id} {u.CanWork} {u.Battery?.PerMille} haul {match.IsHauler(u.Id)}"))}");
            foreach (var b in match.Buildings.Where(b => b.Definition.Value == "cart_yard"))
                output.WriteLine($"   yard {b.Side} in {(stores.At(b.Id)?.InTray is { } tray ? stores.HeldIn(tray) : null)}");
            output.WriteLine("   carts " + string.Join(", ", match.Fleet!.Carts.GroupBy(c => (c.Side, c.Activity)).Select(g => $"{g.Count()} {g.Key}")) + " flat " + match.Units.Count(u => u.IsFlat));
        }
    }
}
