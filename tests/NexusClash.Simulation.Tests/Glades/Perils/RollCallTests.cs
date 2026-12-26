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

/// <summary>Roll Call: dead who work until a Storm, or stand in doors after each.</summary>
public sealed class RollCallTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>Those who were given work are Workers until the next Storm begins, and are gone then.</summary>
    [Fact]
    public void TheDeadWorkUntilTheStorm()
    {
        Match match = TestPerils.Opened("roll_call");
        match.StageWeather(WeatherPhase.Calm);
        TestPerils.Begin(match, "work", 1, new("tools"), 12);
        int before = TestPerils.PeopleOf(match, Cyan);
        TestPerils.WaitForAnswer(match, "work", 20f);
        Assert.Equal(before + 6, TestPerils.PeopleOf(match, Cyan));
        match.StageWeather(WeatherPhase.Storm, number: 2);
        TestMatches.RunTicks(match, 2);
        Assert.Equal(before, TestPerils.PeopleOf(match, Cyan));
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>Its clock is the first Storm after a while. The dead go to a base after it, and lie down for whoever buries them even then.</summary>
    [Fact]
    public void TheBellRingsWithAStormAndABurialEndsIt()
    {
        Match match = TestPerils.Opened("roll_call");
        TestMatches.RunTicks(match, 121 * TickRate.TicksPerSecond);
        Assert.False(TestPerils.Inside(match).HasClockRun);
        match.StageWeather(WeatherPhase.Storm, 2f, number: 3);
        TestPerils.WaitForClock(match);
        UnitState[] dead = [.. match.Units.Where(unit => unit.Definition.Value == "standing_dead")];
        Assert.NotEmpty(dead);
        Vector3 before = dead[0].Position;
        TestMatches.RunTicks(match, 12 * TickRate.TicksPerSecond);
        Assert.NotEqual(before, dead[0].Position);

        TestPerils.Begin(match, "bury", 4, new("stone"), 15);
        TestPerils.WaitForAnswer(match, "bury", 240f);
        Assert.DoesNotContain(match.Units, unit => unit.Definition.Value == "standing_dead");
    }
}
