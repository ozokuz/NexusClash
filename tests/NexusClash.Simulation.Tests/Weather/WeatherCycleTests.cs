using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Weather;

/// <summary>The clock: Calm, Omen and Storm round and round, the same Storms for the same Map seed, and none where the mode or the world has none.</summary>
public sealed class WeatherCycleTests
{
    private static readonly string[] _short =
    [
        "modes.long_combined.Weather.CalmSeconds=4", "modes.long_combined.Weather.OmenSeconds=2", "modes.long_combined.Weather.StormSeconds=6",
        "modes.long_combined.Weather.VaneSeconds=1", "modes.long_combined.Weather.VaneMarkSeconds=2",
    ];

    [Fact]
    public void TheClockGoesRoundAndEachStormIsStrongerUpToTheLimit()
    {
        Match match = TestColonies.Begin(changes: _short);
        StormRecord storm = match.Environment.Storm!;
        List<WeatherPhase> phases = [WeatherPhase.Calm];
        List<int> strengths = [];
        for (int i = 0; i < 25 * TickRate.TicksPerSecond; i++)
        {
            match.Step();
            WeatherView now = Observer.Observe(match, Viewer.Spectator).Weather!;
            if (now.Phase != phases[^1])
            {
                phases.Add(now.Phase);
                strengths.Add(now.Strength);
            }
        }

        Assert.Equal([WeatherPhase.Calm, WeatherPhase.Omen, WeatherPhase.Storm, WeatherPhase.Calm, WeatherPhase.Omen, WeatherPhase.Storm, WeatherPhase.Calm], phases);
        Assert.True(strengths[4] > strengths[1], "The second Storm isn't stronger than the first.");
        Assert.Equal(storm.MostPercent, storm.StrengthOf(1000));
    }

    [Fact]
    public void TheSameMapSeedBringsTheSameStormsWhateverPeopleDo()
    {
        Vector3[] first = StrikesOf(TestColonies.Begin(changes: _short));
        Match other = TestColonies.Begin(changes: _short);
        other.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(0f, 0f, 10f));
        other.Random.NextDouble();

        Assert.NotEmpty(first);
        Assert.Equal(first, StrikesOf(other));
    }

    [Fact]
    public void AModeWithoutACycleShowsNoTraceOfOne()
    {
        Match match = TestMatches.OnFlatGround();
        TestMatches.RunTicks(match, 2);

        Assert.Null(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Weather);
        Assert.All(ShippedDefinitions.Create().Modes.Where(mode => mode.Id != TestColonies.Mode), mode => Assert.Null(mode.Weather));
    }

    /// <summary>Where the strikes of the first two Storms came down.</summary>
    private static Vector3[] StrikesOf(Match match)
    {
        List<Vector3> struck = [];
        for (int i = 0; i < 25 * TickRate.TicksPerSecond; i++)
        {
            struck.AddRange(match.Step().Events.OfType<LightningStruck>().Select(strike => strike.Position));
        }

        return [.. struck];
    }
}
