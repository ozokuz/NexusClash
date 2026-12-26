using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>How a Bot brings its people through the Weather.</summary>
public sealed class BotWeatherTests
{
    [Fact]
    public void ABotKeepsItsPeopleInsideThroughTheStormAndPutsThemBackToWork()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(TestColonies.ForestWorld)
            .WithFactions(ShippedElarans.Id, TestFactions.Clankers)
            .WithGoods(SideId.Cyan, TestTiers.SettlementGoods).WithBot(SideId.Cyan).Build();
        stage.Match.StageWeather(WeatherPhase.Calm, secondsLeft: 60f);
        Assert.True(stage.RunUntil(() => stage.Match.IsStormOn, 200f));
        int people = Count();
        int sheltered = stage.Match.CountSheltered(SideId.Cyan);

        Assert.True(sheltered * 2 > people, $"Only {sheltered} of {people} are inside.");
        Assert.True(stage.RunUntil(() => !stage.Match.IsStormOn, 200f));
        Assert.True(Count() >= sheltered, "Somebody who had a place is gone.");
        Assert.Equal(0, stage.Match.CountSheltered(SideId.Cyan));

        int Count() => stage.Match.Units.Count(unit => unit.Side == SideId.Cyan) + stage.Match.CountSheltered(SideId.Cyan);
    }

    [Fact]
    public void ABotHasItsPowerOffForAsLongAsAFlareLasts()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(TestColonies.MineralPlanet)
            .WithFactions(TestFactions.Clankers, ShippedElarans.Id).AtTier(SideId.Cyan, LongTiers.Settlement)
            // Beyond the shade of the HQ, where a flare can burn it out, and still on its wires.
            .WithStep(match => ScenarioStaging.AddNearHq(match, SideId.Cyan, TestPower.Generator, finished: true, from: 9f)).WithBot(SideId.Cyan).Build();
        Match match = stage.Match;
        EntityId generator = match.Buildings.Single(building => building.Definition == TestPower.Generator).Id;
        FactoryRecipeRecord recipe = match.Definitions.RecipesOf(TestPower.Generator).First(recipe => recipe.MainGood == new DefinitionId("sulphur"));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SwitchRecipe(SideId.Cyan, generator, recipe.Id));
        match.StageGoods(generator, StoreRole.InTray, recipe.Inputs.Times(20));
        stage.RunFor(5f);
        Assert.False(IsOff());
        Assert.False(match.IsCovered(new("shade"), match.GetBuilding(generator)), "The Generator stands in the shade, where no flare burns it out.");

        match.StageWeather(WeatherPhase.Storm, secondsLeft: 20f);
        stage.RunFor(5f);
        Assert.True(IsOff());
        stage.RunFor(20f);
        Assert.False(IsOff());
        Assert.False(match.GetBuilding(generator).IsDamaged);

        bool IsOff() => Observer.Observe(match, Viewer.Of(SideId.Cyan)).SideOf(SideId.Cyan)!.Power!.IsSwitchedOff;
    }
}
