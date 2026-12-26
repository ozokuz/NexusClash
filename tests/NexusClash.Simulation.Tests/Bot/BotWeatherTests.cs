using System.Linq;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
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
}
