using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>Map events in a mode with a Weather cycle: one in each, told of in the Storm before.</summary>
public sealed class WeatherCallsTests
{
    [Fact]
    public void OneComesInEachCalmAndIsToldOfInTheStormBefore()
    {
        MapEventRecord one = TestLongEvents.Barge with { Id = new("one") };
        Match match = TestLongEvents.Begin(TestLongEvents.With(one, one with { Id = new("two") }));
        for (int cycle = 2; cycle <= 3; cycle++)
        {
            Assert.True(TestMatches.RunUntil(match, () => TestMapEvents.Seen(match, SideId.Cyan).Current != null, 800f), $"No Rumour of cycle {cycle}.");
            Assert.Equal((WeatherPhase.Storm, cycle - 1), (match.Weather!.Phase, match.Weather.Number));
            Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent?.Contest != null, 200f));
            Assert.Equal((WeatherPhase.Calm, cycle), (match.Weather.Phase, match.Weather.Number));
            Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent?.Contest == null, 130f));
        }
    }

    /// <summary>One that lasts until the Storm breaks does so also when something brings the Storm early.</summary>
    [Theory]
    [InlineData(WeatherPhase.Calm, EventEnding.WithOmen, WeatherPhase.Omen, WeatherPhase.Storm)]
    [InlineData(WeatherPhase.Omen, EventEnding.WithStorm, WeatherPhase.Storm, WeatherPhase.Calm)]
    public void OneMayLastAsLongAsThePhase(WeatherPhase opens, EventEnding ends, WeatherPhase last, WeatherPhase next)
    {
        Match match = TestLongEvents.Open(TestLongEvents.Barge with { Opens = opens, Ends = ends, StaySeconds = 10_000 });
        Assert.Equal(opens, match.Weather!.Phase);
        match.StageWeather(last, 5f, match.Weather.Number);
        TestLongEvents.Run(match, 4f);
        Assert.NotNull(match.CurrentEvent?.Contest);
        TestLongEvents.Run(match, 2f);
        Assert.NotNull(match.LastEvent);
        Assert.Equal(next, match.Weather.Phase);
    }

    /// <summary>A Weather Engine changes the clock of what everybody knows of as well: with the Calm that it cuts short ends what belonged to it.</summary>
    [Fact]
    public void WhoeverBringsTheStormOnEndsWhatLastsForTheCalm()
    {
        Match match = TestLongEvents.Open(TestLongEvents.Barge with { Ends = EventEnding.WithCalm, StaySeconds = 10_000 });
        match.StageTechnologies(SideId.Cyan, new DefinitionId("weather_engine"));
        EntityId engine = match.AddBuilding(SideId.Cyan, new DefinitionId("weather_engine"), new Vector3(-20f, 0f, 0f));
        match.AddBuilding(SideId.Cyan, TestPower.Pylon, new Vector3(-16f, 0f, 6f));
        match.GetBuilding(match.AddBuilding(SideId.Cyan, new DefinitionId("accumulator"), new Vector3(-16f, 0f, 9f))).Power.Charge = 1_000_000;
        TestLongEvents.Run(match, 1f);
        Assert.NotNull(match.CurrentEvent?.Contest);

        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.PullLever(SideId.Cyan, engine, WeatherLever.Now)).Rejection);
        TestLongEvents.Run(match, 1f);
        Assert.Null(match.CurrentEvent?.Contest);
    }

    /// <summary>A Ruin makes every Storm longer, and a star ends one at once: the Call that belongs to the Calm after it comes with that Calm, not by the clock as it was before.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCallOfTheNextCalmFollowsAStormThatIsLongerOrCutShort(bool isCutShort)
    {
        Match match = TestLongEvents.Begin(TestLongEvents.With(TestLongEvents.Barge), withGlades: true);
        match.AddGlade(new Vector3(6f, 0f, 0f), new("nail"), new("thicket"));
        match.AddBuilding(SideId.Cyan, new("nail"), new Vector3(-10f, 0f, 24f));
        match.StageWeather(WeatherPhase.Omen, 1f);
        Assert.True(TestMatches.RunUntil(match, () => TestMapEvents.Seen(match, SideId.Cyan).Current != null, 200f), "No Rumour in the Storm.");
        Assert.True(match.IsStormOn);
        if (isCutShort)
        {
            ((IEventHost)match).EndStorm(new ContestResult([new ContestStanding(SideId.Cyan, 1, 1)]));
        }

        Assert.True(TestMatches.RunUntil(match, () => !match.IsStormOn, 400f));
        Assert.Null(match.CurrentEvent!.Contest);
        TestLongEvents.Run(match, QuietSeconds(match) + 1f);
        Assert.NotNull(match.CurrentEvent?.Contest);
    }

    private static float QuietSeconds(Match match) => match.Mode.Events!.QuietSeconds;
}
