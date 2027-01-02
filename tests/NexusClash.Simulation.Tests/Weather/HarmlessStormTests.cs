using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Weather;

/// <summary>A world whose Storms only hide the land, and one that has its own Weather in a mode without any: the Restless Dunes.</summary>
public sealed class HarmlessStormTests
{
    [Fact]
    public void ShortCombatHasOneDustAndThenNoWeatherAnyMore()
    {
        EnvironmentRecord dunes = ShippedDefinitions.Create().EnvironmentOrDefault(TestColonies.RestlessDunes);
        MatchDefinitions definitions = ShippedDefinitions.Create().ReachableBy([TestFactions.Clankers], dunes.PlayedIn(TestMatches.ShortCombat.Id).RawResources.Select(raw => raw.Good), TestMatches.ShortCombat.Id, dunes.PlayedIn(TestMatches.ShortCombat.Id));
        Match match = new(new MatchStartSettings(MatchFormat.OneVsOne, 7) { Mode = TestMatches.ShortCombat.Id, Environment = dunes.Id, Factions = [TestFactions.Clankers, TestFactions.Clankers] }, definitions, TestMaps.FlatPathfinder(64, 64));

        match.StageWeather(WeatherPhase.Omen, secondsLeft: 1f);
        Assert.True(TestMatches.RunUntil(match, () => match.IsStormOn, 3f), "No Dust came.");
        Assert.True(match.SightPercentNow < 100, "The Dust hides nothing.");
        match.StageWeather(WeatherPhase.Storm, secondsLeft: 1f);
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);

        Assert.Null(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Weather);
        Assert.Null(match.SecondsToStorm);
        Assert.Equal(100, match.SightPercentNow);
    }

    /// <summary>Nobody has a reason to go inside there, so there is no bell, and no Tier waits for a Storm that somebody could have been left out in.</summary>
    [Fact]
    public void WhereNoStormHarmsAnybodyThereIsNoBellAndNoTierAsksForASafeStorm()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, world: TestColonies.RestlessDunes);
        match.StageWeather(WeatherPhase.Omen);

        Assert.Equal(OrderRejection.NoStormComes, TestMatches.Order(match, SideId.Cyan, MatchOrder.Bell(SideId.Cyan, rings: true)).Rejection);
        Assert.Null(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Sides.First(side => side.Side == SideId.Cyan).Shelter);
        Assert.Null(match.StandingOn(SideId.Cyan, new TierNeedRecord(TierNeedKind.StormsWithNobodyOutside, 1)));
    }
}
