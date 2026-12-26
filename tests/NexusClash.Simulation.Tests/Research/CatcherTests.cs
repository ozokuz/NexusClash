using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Catchers (<see cref="CatcherRecord"/>): what a Storm brings is kept only by who goes out for it.</summary>
public sealed class CatcherTests
{
    private const string FarStrikes = "environments.forest_world.Storm.Hazards.lightning.Strikes.Reach=200";
    private static readonly DefinitionId _pole = new("storm_pole");
    private static readonly DefinitionId _basin = new("storm_basin");

    [Fact]
    public void APoleTakesStrikesUntilItIsFullAndThenTheyHitWhatStandsBesideIt()
    {
        Match match = TestPower.Begin(FarStrikes, "buildings.storm_pole.KnowHow.Catcher.DrawsFrom=300");
        EntityId pole = TestPower.Add(match, _pole, 14f, 0f);
        EntityId pylon = TestPower.Add(match, TestPower.Pylon, 18f, 0f);
        match.StageWeather(WeatherPhase.Storm);
        Assert.Equal(pole, match.StrikeTarget(0).Target);

        Assert.True(TestMatches.RunUntil(match, () => match.CaughtPercentOf(match.GetBuilding(pole)) == 100, 60f), "It never filled.");
        Assert.Equal(match.GetBuilding(pole).MaxHp, match.GetBuilding(pole).Hp);
        Assert.Equal(pylon, match.StrikeTarget(99).Target);
        Assert.Equal(0, match.GetBuilding(pole).Power.Charge);

        // Nor is there anything to study where it draws strikes to, at its owner's door.
        int hp = match.GetBuilding(pylon).Hp;
        Assert.True(TestMatches.RunUntil(match, () => match.Buildings.All(building => building.Id != pylon) || match.GetBuilding(pylon).Hp < hp, 60f), "Nothing hit the pylon.");
        Assert.DoesNotContain(match.StrangePlaces, place => place.Kind == StrangePlaceKind.LightningScar);

        // Nobody came, so nothing is left of it.
        match.StageWeather(WeatherPhase.Calm);
        TestMatches.RunTicks(match, 2);
        Assert.Equal((0, 0), (match.CaughtPercentOf(match.GetBuilding(pole)), match.GetBuilding(pole).Power.Charge));
    }

    [Fact]
    public void AWorkerWhoEmptiesAPoleOutInTheStormGivesItsPowerToTheNetwork()
    {
        Match match = TestPower.Begin(FarStrikes, "buildings.storm_pole.KnowHow.Catcher.DrawsFrom=300");
        EntityId pole = TestPower.Add(match, _pole, -13f, 0f);
        match.StageWeather(WeatherPhase.Storm);
        Assert.True(TestMatches.RunUntil(match, () => match.CaughtPercentOf(match.GetBuilding(pole)) == 100, 60f), "It never filled.");
        EntityId worker = TestColonies.WorkerBeside(match, pole, new Vector3(3f, 0f, 3f));
        Assert.Equal(OrderRejection.None, TestOrders.For(match, MatchOrderKind.EmptyCatcher, [worker], pole).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(pole).Power.Charge > 0, 20f), "Nobody emptied it.");
        TestMatches.RunTicks(match, 2);
        Assert.True(match.PowerOf(SideId.Cyan).Stored > 0);
        Assert.True(match.IsUnitIdle(worker));
    }

    /// <summary>With nobody named the nearest Worker goes, out of the shelter it is in and back into it.</summary>
    [Fact]
    public void WaterFromABasinWaitsInItsTrayAndWhoFetchedItGoesBackInside()
    {
        Match match = TestColonies.Begin();
        EntityId basin = match.AddBuilding(SideId.Cyan, _basin, new Vector3(6f, 0f, 0f));
        match.StageWeather(WeatherPhase.Omen);
        TestWeather.RingAndWait(match);
        match.StageWeather(WeatherPhase.Storm);
        Assert.True(TestMatches.RunUntil(match, () => match.CaughtPercentOf(match.GetBuilding(basin)) > 0, 60f), "It never filled.");
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.EmptyCatcher(SideId.Cyan, basin)).Succeeded);
        UnitState worker = Assert.Single(match.Units, unit => unit.Side == SideId.Cyan && match.WheelOf(unit.Id) == basin);

        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, basin, StoreRole.OutTray).Total > 0, 30f), "Nobody emptied it.");
        Assert.True(TestMatches.RunUntil(match, () => !worker.Inside.IsNone, 30f), "It stayed out.");
        Assert.Null(match.FindGoodsError());
    }

    [Theory]
    [InlineData("forest_world", true)]
    [InlineData("mineral_planet", false)]
    public void ABasinIsBuiltOnlyWhereItRains(string world, bool rains)
    {
        Match match = TestColonies.Begin(world: new DefinitionId(world));
        Assert.Equal(rains, match.Definitions.Buildings.Any(building => building.Id == _basin));
        Assert.Contains(match.Definitions.Buildings, building => building.Id == _pole);
    }
}
