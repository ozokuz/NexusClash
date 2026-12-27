using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>How a Bot of a living Faction gets on where its people carry their air.</summary>
public sealed class BotAirTests
{
    /// <summary>Two minutes are the first trip of whoever builds or gathers out there, and its way back. Not all leave at once, so each is followed by itself.</summary>
    [Fact]
    public void ItsPeopleComeBackForAirInTimeFromTheirFirstTrip()
    {
        StagedMatch stage = OutOfTheAir(StageScenarios.DefaultSeed + 2); // On about one Map in five nobody goes far enough in this time.
        int lowest = 1000;
        bool isBack = false;
        HashSet<EntityId> low = [];
        List<TickEvent> events = [];
        stage.RunFor(170f, result =>
        {
            events.AddRange(result.Events.Where(each => each is OutOfAir or AirLow or EntityDestroyed));
            foreach (UnitState unit in stage.Match.Units.Where(unit => unit.Air != null))
            {
                lowest = System.Math.Min(lowest, unit.Air!.PerMille);
                if (unit.Air.PerMille < 500)
                {
                    low.Add(unit.Id);
                }

                isBack |= unit.Air.PerMille > 500 && low.Contains(unit.Id);
            }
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

    private static StagedMatch OutOfTheAir(int seed = StageScenarios.DefaultSeed)
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(seed).InMode(TestColonies.Mode).InWorld(TestColonies.MineralPlanet)
            .WithFactions(ShippedElarans.Id, TestFactions.Clankers)
            .WithGoods(SideId.Cyan, [new(new("petrified_wood"), 400), new(ShippedGoods.Ore, 200), new(TestColonies.Stone, 100), new(TestColonies.Planks, 100), new(new("ice"), 40)]).WithBot(SideId.Cyan).Build();
        stage.Match.StageWeather(WeatherPhase.Calm, secondsLeft: 600f);
        return stage;
    }
}
