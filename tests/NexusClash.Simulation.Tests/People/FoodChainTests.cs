using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.People;

/// <summary>Food on its way from the ground to the table.</summary>
public sealed class FoodChainTests
{
    private static readonly DefinitionId _bread = new("bread");
    private const int MealSeconds = 60;

    /// <summary>Bread comes by Cart from a Bakery beside a Depot far away. The road is torn up, and laid again when everybody is hungry.</summary>
    [Fact]
    public void AColonyWhoseFoodRoadIsCutSlowsDownAndRecoversAndNobodyDies()
    {
        Match match = TestColonies.Begin(tier: LongTiers.Settlement, changes:
        [
            $"modes.long_combined.People.MealSeconds={MealSeconds}", "modes.long_combined.People.HungryAfterSeconds=20", "buildings.elaran_hq.Housing=8",
        ]);
        match.StageWeather(WeatherPhase.Calm, secondsLeft: 3600f); // A Storm would hurt those outside, and this is about hunger.
        EntityId hq = TestColonies.HqOf(match);
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(TestColonies.Stone, 200)]);
        EntityId depot = TestCarts.AddDepot(match, new Vector3(18f, 0f, 0f), _bread, 10);
        match.Stores!.At(depot)!.Haulers = 1;
        EntityId bakery = match.AddBuilding(SideId.Cyan, new DefinitionId("bakery"), new Vector3(18f, 0f, 8f));
        FillBakery();
        TestColonies.Crew(match, bakery);
        TestColonies.WorkerBeside(match, depot, new Vector3(0f, 0f, 3f));
        (Vector3 West, Vector3 East) road = (new(-16.5f, 0f, 0.5f), new(15.5f, 0f, 0.5f));
        Lay();
        match.AddCart(SideId.Cyan, depot);
        TestCarts.Draw(match, depot, hq, _bread);

        TestMatches.RunTicks(match, TickRate.TicksPerSecond * MealSeconds * 4);
        int people = match.UnitCountOf(SideId.Cyan);
        Assert.Equal(0, match.FoodOf(SideId.Cyan)!.Value.Hungry);
        Assert.True(TestCarts.HeldAt(match, hq, _bread) > 0);

        Assert.True(TestRoads.TearUp(match, road.West, road.East, TestColonies.WorkersOf(match)[..2]).Succeeded);
        EntityId[] atHome = TestColonies.WorkersOf(match)[..2];
        Assert.True(TestMatches.RunUntil(match, () => atHome.All(id => match.WorkerSpeedOf(match.GetUnit(id)) < 1f), MealSeconds * 15f));

        FillBakery();
        Lay();
        Assert.True(TestMatches.RunUntil(match, () => match.FoodOf(SideId.Cyan)!.Value.Hungry == 0 && atHome.All(id => match.WorkerSpeedOf(match.GetUnit(id)) == 1f), MealSeconds * 6f));
        Assert.True(match.UnitCountOf(SideId.Cyan) >= people);

        void FillBakery() =>
            match.StageGoods(bakery, StoreRole.InTray, [.. match.ActiveRecipeOf(match.GetBuilding(bakery))!.Inputs.Select(input => input with { Amount = input.Amount * 14 })]);

        void Lay()
        {
            Assert.True(TestRoads.Place(match, RoadKind.Dirt, road.West, road.East, TestColonies.WorkersOf(match)[..2]).Succeeded);
            Assert.True(TestMatches.RunUntil(match, () => TestRoads.LaidOf(match, RoadKind.Dirt) >= 30, 120f));
        }
    }
}
