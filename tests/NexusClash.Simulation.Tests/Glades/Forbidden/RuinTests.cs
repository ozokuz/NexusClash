using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Forbidden;

/// <summary>Ruins: what each changes where it stands, for whom, and what it takes for that.</summary>
public sealed class RuinTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>No Storm comes near the Nail, for whoever stands there, but every Storm is longer; and when it falls, all of them hit those who stand there.</summary>
    [Fact]
    public void TheNailTurnsStormsAwayAndMakesThemLonger()
    {
        Match match = TestPerils.Closed("nail");
        EntityId nail = match.AddBuilding(Cyan, new("nail"), new Vector3(-10f, 0f, 24f));
        match.StageWeather(WeatherPhase.Omen, 1f, number: 3);
        UnitState near = Worker(match, new Vector3(-12f, 0f, 16f));
        UnitState far = Worker(match, new Vector3(-12f, 0f, -24f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsStormOn, 5f));
        Assert.True(match.SecondsToStormOrEnd > match.Mode.Weather!.StormSeconds + 50f);
        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);
        Assert.Equal(near.MaxHp, near.Hp);
        Assert.True(far.Hp < far.MaxHp);

        int left = far.Hp;
        match.Submit(Cyan, MatchOrder.DebugDestroy(Cyan, nail));
        TestMatches.RunTicks(match, 1);
        Assert.True(near.Hp < near.MaxHp);
        Assert.Equal(left, far.Hp);
    }

    private static UnitState Worker(Match match, Vector3 at, SideId side = Orange) => match.GetUnit(match.SpawnUnit(side, TestColonies.WorkerOf(match), at));
}
