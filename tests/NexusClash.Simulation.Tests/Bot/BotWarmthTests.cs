using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>How a Bot keeps what it builds warm in a world where cold buildings freeze shut.</summary>
public sealed class BotWarmthTests
{
    private static readonly DefinitionId _coal = new("coal");
    private static readonly DefinitionId _hearth = new("hearth");
    private static readonly DefinitionId _planks = new("planks");
    private static readonly DefinitionId _stone = new("stone");

    /// <summary>The Sawmill stands too far out for the fire at the HQ, and for haulers.</summary>
    [Fact]
    public void ABotPutsAFireBesideWhatStandsInTheColdAndBringsItFuel()
    {
        StagedMatch stage = Begin(coal: 200)
            .WithStep(match => ScenarioStaging.AddNearHq(match, SideId.Cyan, TestColonies.Sawmill, finished: true, from: 26f)).WithBot(SideId.Cyan).Build();
        Match match = stage.Match;
        BuildingState sawmill = match.Buildings.Single(building => building.Side == SideId.Cyan && building.Definition == TestColonies.Sawmill);
        DefinitionId warmth = match.Environment.Warmth!.Kind;
        Assert.False(match.IsCovered(warmth, sawmill.Position, SideId.Cyan));

        Assert.True(stage.RunUntil(() => match.IsCovered(warmth, sawmill.Position, SideId.Cyan), 420f), "Nobody warmed the Sawmill.");
    }

    [Fact]
    public void ABotLetsItsFiresBurnLowInAStormItHasNoFuelFor()
    {
        Assert.True(BurnsLowInAStorm(coal: 5));
        Assert.False(BurnsLowInAStorm(coal: 200));

        static bool BurnsLowInAStorm(int coal)
        {
            StagedMatch stage = Begin(coal).WithBot(SideId.Cyan).Build();
            stage.Match.StageWeather(WeatherPhase.Storm, secondsLeft: 60f);
            stage.RunFor(5f);
            return stage.Match.Buildings.Single(building => building.Side == SideId.Cyan && building.Definition == _hearth).Warmth.StaysLow;
        }
    }

    private static ScenarioBuilder Begin(int coal) => ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(TestColonies.LongFrost)
        .WithFactions(ShippedElarans.Id, TestFactions.Clankers).WithGoods(SideId.Cyan, [new(_coal, coal), new(ShippedGoods.Wood, 200), new(ShippedGoods.Ore, 200), new(_stone, 60), new(_planks, 40)]);
}
