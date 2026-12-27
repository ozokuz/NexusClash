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

/// <summary>The Long Walk Home: an engine that is a building once somebody has carried it home.</summary>
public sealed class CourierShipTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>One of the crew carries the engine; at the HQ it stands and makes power, and those who were left behind work for the rival.</summary>
    [Fact]
    public void TheEngineIsAGeneratorAtHome()
    {
        Match match = TestPerils.Opened("courier_ship");
        TestPerils.Begin(match, "engine", 2);
        TestPerils.WaitForAnswer(match, "engine", 50f);
        Assert.Equal(5, match.Units.Count(unit => unit.Side == Orange && Vector3.Distance(unit.Position, TestGlades.Middle) < 6f));
        Assert.True(TestMatches.RunUntil(match, () => match.Buildings.Any(building => building is { Side: Cyan, Definition.Value: "courier_engine", IsOperational: true }), 90f));
        Assert.Empty(TestPerils.Burdens(match));
    }
}
