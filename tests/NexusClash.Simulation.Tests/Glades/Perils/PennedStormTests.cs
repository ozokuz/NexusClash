using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Perils;

/// <summary>The Penned Storm: Weather of its own, and a run for one at a time.</summary>
public sealed class PennedStormTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>Whoever lets it out has the Storm begin for everybody.</summary>
    [Fact]
    public void LettingItOutBringsTheStorm()
    {
        Match match = TestPerils.Opened("penned_storm");
        match.StageWeather(WeatherPhase.Calm);
        TestPerils.Begin(match, "let_out", 1);
        TestPerils.WaitForAnswer(match, "let_out", 30f);
        Assert.Equal(WeatherPhase.Storm, match.Weather!.Phase);
    }

    /// <summary>One can run for Crystals; a second in the Camp comes out hurt.</summary>
    [Fact]
    public void OnlyOneCanRunAtATime()
    {
        Match match = TestPerils.Opened("penned_storm");
        EntityId camp = TestGlades.AddCamp(match, Cyan);
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, camp, new("run")));
        EntityId[] crew = TestGlades.Workers(match, Cyan, 2);
        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.ForUnits(MatchOrderKind.Crew, Cyan, crew, camp)).Succeeded);
        TestPerils.WaitForAnswer(match, "run", 40f);
        Assert.Single(crew, unit => match.TryGetUnit(unit, out UnitState? each) && each!.Hurt != null);
    }
}
