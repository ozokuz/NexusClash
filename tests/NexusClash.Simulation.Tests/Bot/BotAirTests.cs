using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>How a Bot of a living Faction gets on where its people carry their air.</summary>
public sealed class BotAirTests
{
    [Fact]
    [Trait("Category", "Soak")]
    public void ABotOfALivingFactionLosesNobodyForWantOfAirAndGathersAllTheSame()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(TestColonies.MineralPlanet)
            .WithFactions(ShippedElarans.Id, TestFactions.Clankers)
            .WithGoods(SideId.Cyan, [new(new("petrified_wood"), 400), new(ShippedGoods.Ore, 200), new(TestColonies.Stone, 100), new(TestColonies.Planks, 100), new(new("ice"), 40)]).WithBot(SideId.Cyan).Build();
        stage.Match.StageWeather(WeatherPhase.Calm, secondsLeft: 600f);
        List<TickEvent> events = [];
        bool anyLow = false;
        stage.RunFor(420f, result =>
        {
            events.AddRange(result.Events.Where(each => each is OutOfAir or AirLow or EntityDestroyed));
            anyLow |= stage.Match.Units.Any(unit => unit.Air is { PerMille: < 500 });
        });

        Assert.Empty(events);
        Assert.True(anyLow, "Nobody ever left the air.");
        Assert.True(TestMatches.GoodsOf(stage.Match, SideId.Cyan)[ShippedGoods.Crystal] > 0, "Nobody gathered any Crystal, which all lies out of the air.");
    }
}
