using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Batteries;

/// <summary>
/// The first ten minutes of the Clankers in Long Combined on a real map, with roads: longer than any battery lasts. Two Stations feed a Metal
/// Factory by way of the HQ. There is no Charging Station, as a new player may not know of them yet, and nobody looks after the batteries.
/// </summary>
public sealed class ClankerOpeningTests
{
    private const int Minutes = 10;
    private static readonly DefinitionId _slag = new("slag");

    [Theory]
    [InlineData("forest_world", "wood", "wood", 0.75f)]
    [InlineData("mineral_planet", "petrified_wood", "sulphur", 0.75f)]
    [InlineData("restless_dunes", "petrified_wood", "sulphur", 0.75f)]
    [InlineData("drowned_moor", "wood", "wood", 0.5f)] // The tide covers the Ore for two of the last five minutes.
    public void TheHqKeepsTheFirstRobotsGoingAndTakesTheirSlag(string world, string gathered, string burned, float later)
    {
        DefinitionId fuel = new(burned);
        Match match = TestColonies.BeginOnMap(new DefinitionId(world), TestFactions.Clankers, depositYield: 5f);
        if (match.Weather != null)
        {
            match.StageWeather(WeatherPhase.Calm, secondsLeft: 3600f); // A Storm would hurt those outside, and nobody rings the bell here.
        }

        EntityId hq = TestColonies.HqOf(match);
        EntityId factory = ScenarioStaging.AddNearHq(match, SideId.Cyan, TestMatches.MetalFactory, finished: true, reach: 9f);
        CartColony.Join(match, hq, factory);
        foreach (string good in (string[])[gathered, "ore"])
        {
            CartColony.Join(match, hq, ScenarioStaging.AddStation(match, SideId.Cyan, new DefinitionId(good), workers: 4));
        }

        FactoryRecipeRecord recipe = match.Definitions.RecipesOf(TestMatches.MetalFactory).First(recipe => recipe.OnDeposit == null && recipe.Inputs[fuel] > 0);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SwitchRecipe(SideId.Cyan, factory, recipe.Id));
        match.Stores!.At(hq)!.Haulers = 3;
        ScenarioStaging.SpawnNear(match, SideId.Cyan, TestMatches.Worker, 3, match.GetBuilding(hq).Position, 4f);
        if (fuel != ShippedGoods.Wood)
        {
            // Where nobody starts with Wood, as nothing is built of it, somebody has to have found another fuel first.
            match.StageGoods(hq, StoreRole.Depot, [new GoodAmount(fuel, 40)]);
        }

        GoodAmounts opening = TestMatches.GoodsOf(match, SideId.Cyan);
        List<int> metal = [];
        int charged = 0;
        for (int minute = 0; minute < Minutes; minute++)
        {
            metal.Add(0);
            for (int second = 0; second < 60; second++)
            {
                for (int tick = 0; tick < TickRate.TicksPerSecond; tick++)
                {
                    match.Step();
                }

                // What was made and what is over is put to use; only the slag stays. Neither fuel nor the Deposits run out.
                GoodAmounts now = TestMatches.GoodsOf(match, SideId.Cyan);
                metal[^1] += now[ShippedGoods.Metal] - opening[ShippedGoods.Metal];
                match.Goods.TryCharge(SideId.Cyan, GoodsContext.SideWide, [.. now.Where(good => good.Good != _slag).Select(good => good with { Amount = SimMath.Max(0, good.Amount - opening[good.Good]) })]);
                match.StageGoods(hq, StoreRole.Depot, [new GoodAmount(fuel, SimMath.Max(0, opening[fuel] - now[fuel]))]);

                Assert.DoesNotContain(match.Units, unit => unit.IsFlat);
                Assert.NotEqual(ReasonKind.WasteUnwanted, match.WhyStopped(match.GetBuilding(factory))?.Cause.Kind);
                charged = SimMath.Max(charged, match.CountChargingAt(match.GetBuilding(hq)).Charging);
            }
        }

        string all = string.Join(", ", metal);
        Assert.Null(match.FindGoodsError());
        Assert.True(charged > 0 && metal[1..5].Min() > 0, all);
        Assert.True(metal[5..].Sum() > metal[..5].Sum() * later, all);
    }

    /// <summary>Bots don't build Charging Stations yet (#133), so all their Robots live from the pads of their HQ: those are enough for as many as they can have.</summary>
    [Theory]
    [Trait("Category", "Soak")]
    [InlineData("forest_world")]
    [InlineData("mineral_planet")]
    public void ClankerBotsGetByWithThePadsOfTheirHq(string world)
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed)
            .InMode(TestColonies.Mode).InWorld(new DefinitionId(world)).WithFactions(TestFactions.Clankers, TestFactions.Clankers).WithBots()
            .ForEachSide((builder, side) => builder.WithUnits(side, TestMatches.Worker, 8).WithUnits(side, TestMatches.CombatRobot, 12)).Build();
        List<string> course = [];
        for (int minute = 1; minute <= 20 && !stage.Match.Outcome.IsOver; minute++)
        {
            stage.RunFor(60f);
            int all = stage.Match.Units.Count(unit => unit.Battery != null);
            int flat = stage.Match.Units.Count(unit => unit.IsFlat);
            course.Add($"{flat}/{all}");

            // One that chased somebody across the map may lie there: no Bot goes to help it.
            Assert.True(flat * 6 <= all, string.Join(", ", course));
        }
    }
}
