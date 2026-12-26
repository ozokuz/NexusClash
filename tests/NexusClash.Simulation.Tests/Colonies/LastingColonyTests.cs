using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Colonies;

/// <summary>
/// Colonies that work for an hour of match time without a player (<see cref="RunningColony"/>): nothing leaks and nothing locks. Goods are
/// counted after every tick, and what is made in the last ten minutes is held against what was made in the first ones. <c>COLONY_DRAW</c> has other Workers walk out and be hurt: judge a change of the balance by several.
/// </summary>
[Trait("Category", "Soak")]
public sealed class LastingColonyTests(ITestOutputHelper output)
{
    private const int Minutes = 60;
    private const int WindowMinutes = 10;

    /// <summary>For how long somebody may carry one load, and a Cart stand on the road.</summary>
    private const int LongestTicks = 4 * 60 * TickRate.TicksPerSecond;

    [Theory]
    [InlineData("forest_world")]
    [InlineData("mineral_planet")]
    public void ASmallColonyGoesOnForAnHour(string world) =>
        Watch(RunningColony.Small(new DefinitionId(world)).Build(), RunningColony.MadeIn(new DefinitionId(world), isTown: false));

    [Theory]
    [InlineData("forest_world")]
    [InlineData("mineral_planet")]
    public void ATownWithPowerAndRailBedGoesOnForAnHour(string world) =>
        Watch(RunningColony.Town(new DefinitionId(world)).Build(), RunningColony.MadeIn(new DefinitionId(world), isTown: true));

    [Theory]
    [InlineData("forest_world")]
    [InlineData("mineral_planet")]
    public void AColonyUnderRaidsGoesOnForAnHour(string world)
    {
        StagedMatch colony = RunningColony.Raided(new DefinitionId(world)).Build();
        int robberies = 0;
        int lost = 0;
        (int roads, int fewestRoads) = (Roads(), int.MaxValue);
        (int carts, int fewestCarts) = (colony.Match.Fleet!.Carts.Count, int.MaxValue);

        Watch(colony, RunningColony.MadeIn(new DefinitionId(world), isTown: false), result =>
        {
            robberies += result.Events.OfType<RobberyStarted>().Count();
            lost += result.Events.OfType<EntityDestroyed>().Count();
            fewestCarts = Math.Min(fewestCarts, colony.Match.Fleet.Carts.Count);
            fewestRoads = colony.Match.Tick % TickRate.TicksPerSecond == 0 ? Math.Min(fewestRoads, Roads()) : fewestRoads;
        });

        output.WriteLine($"{robberies} robberies, {lost} Units and buildings lost, {fewestCarts} of {carts} Carts and {fewestRoads} of {roads} cells of road at the worst.");
        Assert.True(robberies > 0 && lost > 0 && fewestCarts < carts && fewestRoads < roads, "The raids did no harm.");

        int Roads() => colony.Match.Roads!.Codes.ToArray().Count(code => code != 0);
    }

    private void Watch(StagedMatch colony, DefinitionId[] goods, Action<TickResult>? onTick = null)
    {
        Match match = colony.Match;
        if (System.Environment.GetEnvironmentVariable("COLONY_DRAW") is string draw)
        {
            match.EventRandom.Restore(ulong.Parse(draw));
        }

        LocalStores stores = match.Stores!;
        int[] kinds = [.. goods.Select(stores.IndexOf)];
        Dictionary<EntityId, (Haul Haul, long Since)> loads = [];
        long[] made = [.. kinds.Select(Made)];
        long[] first = [];
        for (int minute = WindowMinutes; minute <= Minutes; minute += WindowMinutes)
        {
            colony.RunFor(WindowMinutes * 60f, result =>
            {
                Assert.Null(match.FindGoodsError());
                onTick?.Invoke(result);
                if (match.Tick % TickRate.TicksPerSecond == 0)
                {
                    LookForStuck();
                }
            });

            long[] window = [.. kinds.Select((kind, i) => Made(kind) - made[i])];
            made = [.. kinds.Select(Made)];
            output.WriteLine($"Minute {minute}: {string.Join(", ", goods.Zip(window, (good, amount) => $"{amount} {good}"))}. {State()}");
            first = first.Length == 0 ? window : first;
            Assert.All(goods.Select((good, i) => (good, i)), each => Assert.True(window[each.i] * 2 >= first[each.i], $"Of {first[each.i]} {each.good} in the first {WindowMinutes} minutes only {window[each.i]} are left by minute {minute}. {State()}"));
        }

        Assert.True(match.Units.Count(unit => unit.IsFlat && unit.Side == SideId.Cyan) == 0, State());
        Assert.All(match.Units.Concat(match.UnitsInside), unit => Assert.Equal(0, unit.TicksToRest));
        Assert.True(match.Piles.Count < 10, State());

        string People() => string.Join(", ", match.Fleet!.Lines.Select(line => line.Side).Distinct().Order().Select(side => $"{side} at Tier {match.TierOf(side)?.Id}, "
            + $"mood {match.MoodOf(side)?.Step} for {string.Join(" and ", match.MoodCausesOf(side).Where(cause => cause.Steps < 0).Select(cause => $"{cause.Kind} {cause.Good} {cause.Steps}"))}, {match.Units.Concat(match.UnitsInside).Count(unit => unit.Side == side)} people of whom {match.Units.Concat(match.UnitsInside).Count(unit => unit.Side == side && unit.Hurt != null)} are hurt"));

        long Made(int kind) => stores.Ledger[GoodsFlow.Deposited, kind];

        void LookForStuck()
        {
            foreach (CartState cart in match.Fleet!.Carts)
            {
                Assert.True(cart.Waited < LongestTicks, $"A Cart stands at {cart.Position} on its way. {State()}");
            }

            // A Cart may have to wait for room for as long as nobody uses what it brings.
            Dictionary<EntityId, (Haul Haul, long Since)> before = loads;
            loads = stores.Hauls.Where(haul => match.Fleet.Find(haul.Carrier) == null).ToDictionary(
                haul => haul.Carrier, haul => before.TryGetValue(haul.Carrier, out (Haul Haul, long Since) load) && load.Haul == haul ? load : (haul, match.Tick));
            Assert.All(loads.Values, load => Assert.True(match.Tick - load.Since < LongestTicks, $"{load.Haul} takes for ever. {match.Units.Concat(match.UnitsInside).FirstOrDefault(unit => unit.Id == load.Haul.Carrier)?.Position} {State()}"));
        }

        string State() => $"{People()}, {match.Units.Count(unit => unit.IsFlat)} flat, {match.Units.Concat(match.UnitsInside).Count(unit => unit.TicksToRest > 0)} tired, {match.Piles.Count} crates, {stores.Hauls.Count} loads, Carts "
            + $"{string.Join(", ", match.Fleet!.Carts.CountBy(cart => cart.Activity).Select(each => $"{each.Value} {each.Key}"))}. Stands still: "
            + string.Join("; ", match.Buildings.Select(building => (building, Why: match.WhyStopped(building))).Where(each => each.Why != null)
                .Select(each => $"{each.building.Side} {each.building.Definition} {string.Join(" < ", each.Why!.Steps.Select(step => $"{step.Kind} {step.Good}"))}"));
    }
}
