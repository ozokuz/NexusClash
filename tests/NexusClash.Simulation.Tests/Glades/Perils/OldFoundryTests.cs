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

/// <summary>Nobody Turned It Off: a clock that ends in a blast.</summary>
public sealed class OldFoundryTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>Whoever stands near when it bursts is hurt, the Cover is gone, and Ore lies open for anybody.</summary>
    [Fact]
    public void ItBurstsWhenNobodyShutsItOff()
    {
        Match match = TestPerils.Opened("old_foundry");
        TestMatches.RunTicks(match, 230 * TickRate.TicksPerSecond);
        UnitState near = match.GetUnit(match.SpawnUnit(Orange, TestColonies.WorkerOf(match), TestGlades.Middle + new Vector3(4f, 0f, 0f)));
        int deposits = match.Deposits.Count;
        TestPerils.WaitForClock(match);
        TestMatches.RunTicks(match, 2);
        Assert.True(near.Hurt != null || !near.IsAlive);
        Assert.Equal(deposits + 1, match.Deposits.Count);
        Assert.True(match.TryValidateDestination(TestColonies.WorkersOf(match)[0], TestGlades.Middle + new Vector3(0f, 0f, 6f), out _, out _));
    }

    /// <summary>A crew that shuts the valves owns what stands there, and the clock is off.</summary>
    [Fact]
    public void ShutValvesMakeItASmelterOfThatSide()
    {
        Match match = TestPerils.Opened("old_foundry");
        TestPerils.Begin(match, "valves", 4, new("tools"), 4);
        TestPerils.WaitForAnswer(match, "valves", 100f);
        Assert.Contains(match.Buildings, building => building is { Side: Cyan, Definition.Value: "smelter", IsOperational: true });
        TestMatches.RunTicks(match, 200 * TickRate.TicksPerSecond);
        Assert.False(TestPerils.Inside(match).HasClockRun);
    }
}
