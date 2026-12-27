using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Forbidden;

/// <summary>The Old Shoulder: how it wakes, and what its walk leaves.</summary>
public sealed class OldShoulderTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>Its head turned to the rival, it hits what stands on its way there and nobody beside it, leaves the HQ standing, and is gone at the edge of the Map.</summary>
    [Fact]
    public void ATurnedGiantWalksThroughTheRival()
    {
        Match match = TestPerils.Closed("old_shoulder");
        BuildingState hq = match.Buildings.First(building => building.Side == Orange);
        TestGlades.Answer(match, new("turn"));
        match.StageWeather(WeatherPhase.Calm);
        UnitState below = match.GetUnit(match.SpawnUnit(Orange, TestColonies.WorkerOf(match), new Vector3(17f, 0f, 0f)));
        UnitState beside = match.GetUnit(match.SpawnUnit(Orange, TestColonies.WorkerOf(match), new Vector3(17f, 0f, 12f)));
        Assert.NotNull(Assert.Single(TestDeals.Seen(match, Orange).Glades!.Giants).Seconds);
        TestMatches.RunTicks(match, 50 * TickRate.TicksPerSecond);
        Assert.Equal(below.MaxHp, below.Hp);

        Assert.True(TestMatches.RunUntil(match, () => match.Giants.Count == 0, 120f), "It never left the Map.");
        Assert.False(below.IsAlive);
        Assert.Equal(beside.MaxHp, beside.Hp);
        Assert.True(hq.IsAlive && hq.Hp < hq.MaxHp);
    }

    /// <summary>Quiet lets it sleep deeper; whoever's load wakes it pays, and the Glade is over.</summary>
    [Fact]
    public void LoadsWakeItAndQuietLetsItSleep()
    {
        Match match = TestGlades.BeginShort(new("old_shoulder"));
        match.AddBuilding(Orange, new("sawmill"), new Vector3(24f, 0f, 14f));
        match.StageUnrest(match.Glades[0], 900);
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.InRange(match.UnrestIn(match.Glades[0])!.Value, 800, 899);

        TestGlades.AnswerShort(match, Orange, new("mine"));
        Assert.Null(TestDeals.Seen(match, Cyan).Glades!.All[0].Content?.Unrest);
        Assert.True(match.Glades[0].IsOver);
        Assert.Contains(match.Buildings, building => building.Side == Orange && match.IsHeldUp(building));
        Assert.DoesNotContain(match.Buildings, building => building.Side == Cyan && match.IsHeldUp(building));
    }
}
