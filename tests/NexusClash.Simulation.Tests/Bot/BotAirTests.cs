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
    /// <summary>The first carry Goods to the sites out there. Four minutes are the first long trip of who builds there after that, and its way back.</summary>
    [Fact]
    public void ItsPeopleComeBackForAirInTimeFromTheirFirstTrip()
    {
        StagedMatch stage = OutOfTheAir();
        int lowest = 1000;
        bool isBack = false;
        List<TickEvent> events = [];
        stage.RunFor(240f, result =>
        {
            events.AddRange(result.Events.Where(each => each is OutOfAir or AirLow or EntityDestroyed));
            int least = stage.Match.Units.Where(unit => unit.Air != null).Min(unit => unit.Air!.PerMille);
            lowest = System.Math.Min(lowest, least);
            isBack |= lowest < 500 && least > 500;
        });

        Assert.Empty(events);
        Assert.True(isBack, $"The least anybody had was {lowest} per mille.");
    }

    [Fact]
    [Trait("Category", "Soak")]
    public void ABotOfALivingFactionLosesNobodyForWantOfAirAndGathersAllTheSame()
    {
        StagedMatch stage = OutOfTheAir();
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

    private static StagedMatch OutOfTheAir()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(TestColonies.MineralPlanet)
            .WithFactions(ShippedElarans.Id, TestFactions.Clankers)
            .WithGoods(SideId.Cyan, [new(new("petrified_wood"), 400), new(ShippedGoods.Ore, 200), new(TestColonies.Stone, 100), new(TestColonies.Planks, 100), new(new("ice"), 40)]).WithBot(SideId.Cyan).Build();
        stage.Match.StageWeather(WeatherPhase.Calm, secondsLeft: 600f);
        return stage;
    }
}
