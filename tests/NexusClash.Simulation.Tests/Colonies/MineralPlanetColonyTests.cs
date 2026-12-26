using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Colonies;

/// <summary>Colonies on the Mineral Planet, where the living carry their air, that grow by what they gather and make there.</summary>
public sealed class MineralPlanetColonyTests(ITestOutputHelper output)
{
    /// <summary>An Outpost comes through its first Flare, pays its Bill with what it cut and melted from the planet, and is a Settlement. Nobody is lost on the way, to the Flare or for want of air.</summary>
    [Theory]
    [InlineData("elarans")]
    [InlineData("clankers")]
    public void AnOutpostGrowsIntoASettlementThere(string faction)
    {
        StagedMatch colony = RunningColony.Outpost(TestColonies.MineralPlanet, new DefinitionId(faction)).Build();
        Match match = colony.Match;
        match.StageWeather(WeatherPhase.Calm, secondsLeft: 90f);
        int people = match.Units.Concat(match.UnitsInside).Count(unit => unit.Side == SideId.Cyan);
        List<TickEvent> events = [];

        bool grew = colony.RunUntil(() => TestTiers.TierOf(match) >= LongTiers.Settlement, 900f, result => events.AddRange(result.Events.Where(each => each is AirLow or OutOfAir or StormPassed)));

        output.WriteLine($"{match.Tick / TickRate.TicksPerSecond} s, {string.Join(", ", events)}");
        Assert.True(grew, $"By {match.Tick / TickRate.TicksPerSecond} s only {TestTiers.Paid(match)} was paid; {TestMatches.GoodsOf(match, SideId.Cyan)} lies there. {TestTiers.SideAsSeenBy(match, SideId.Cyan).Tier}. {string.Join(", ", events)}");
        Assert.DoesNotContain(events, each => each is AirLow or OutOfAir);
        Assert.Equal(people, match.Units.Concat(match.UnitsInside).Count(unit => unit.Side == SideId.Cyan));
        Assert.Null(match.FindGoodsError());
    }
}
