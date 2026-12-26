using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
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
}
