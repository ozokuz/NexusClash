using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>Construction: Workers at work build it, speed with diminishing returns, progress kept when builders leave (ADR 0003).</summary>
public sealed class ConstructionTests
{
    private static readonly Vector3 _open = new(6f, 0f, 6f);

    [Theory]
    [InlineData(1, 1f)]
    [InlineData(2, 1.5f)]
    [InlineData(3, 1.75f)]
    public void MoreBuildersBuildFasterWithDiminishingReturns(int builders, float multiplier)
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = PlaceSite(match);
        Vector3[] spots = [new(8.2f, 0f, 6f), new(3.8f, 0f, 6f), new(6f, 0f, 8.2f)];
        for (int i = 0; i < builders; i++)
        {
            AddBuilder(match, site, spots[i]);
        }

        Tick(match, TickRate.TicksPerSecond);

        Assert.Equal(multiplier, match.GetBuilding(site).ConstructionElapsed, 3);
        Assert.Equal(multiplier, BuildingState.ConstructionSpeedMultiplier(builders, match.Definitions.Rules), 5);
    }

    [Fact]
    public void ASiteWithoutBuildersAtWorkKeepsItsProgress()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = PlaceSite(match);
        EntityId robot = AddBuilder(match, site, new Vector3(8.2f, 0f, 6f));
        Tick(match, TickRate.TicksPerSecond);
        float progress = match.GetBuilding(site).ConstructionElapsed;
        Assert.True(progress > 0f);

        // A builder still walking there isn't at work.
        TestOrders.Move(match, [robot], new Vector3(-10f, 0f, -10f));
        EntityId walking = AddBuilder(match, site, new Vector3(-10f, 0f, 10f));
        Tick(match, TickRate.TicksPerSecond);
        Assert.Equal(new[] { walking }, match.GetBuilding(site).Builders);
        Assert.Equal(BuilderPhase.MovingToConstructionSite, match.GetRobot(walking).Builder!.Phase);
        Assert.Equal(progress, match.GetBuilding(site).ConstructionElapsed);

        // A builder given another Order leaves the site.
        TestOrders.Move(match, [walking], new Vector3(-10f, 0f, 10f));
        Tick(match, TickRate.TicksPerSecond);
        Assert.Equal(progress, match.GetBuilding(site).ConstructionElapsed);
        Assert.Empty(match.GetBuilding(site).Builders);
    }

    [Fact]
    public void ASiteFinishesAfterItsConstructionTimeAndLetsItsBuildersGo()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = PlaceSite(match);
        AddBuilder(match, site, new Vector3(8.2f, 0f, 6f));

        Tick(match, 10 * TickRate.TicksPerSecond - 1);
        Assert.True(match.GetBuilding(site).IsUnderConstruction);
        TickResult finished = match.Step();

        ConstructionFinished done = Assert.Single(finished.Events.OfType<ConstructionFinished>());
        Assert.Equal((site, SideId.Cyan), (done.Building, done.Side));

        BuildingState building = match.GetBuilding(site);
        Assert.False(building.IsUnderConstruction);
        Assert.True(building.IsOperational);
        Assert.Empty(building.Builders);
        EntityId late = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(8.2f, 0f, 6f));
        Assert.Equal(OrderRejection.AlreadyComplete, TestOrders.For(match, MatchOrderKind.Build, [late], site).Rejection);
    }

    [Fact]
    public void NothingProgressesOnceTheMatchHasEnded()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = PlaceSite(match);
        AddBuilder(match, site, new Vector3(8.2f, 0f, 6f));

        TestMatches.Order(match, SideId.Orange, MatchOrder.Surrender(SideId.Orange));
        Assert.True(match.Outcome.IsOver);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);

        Assert.Equal(0f, match.GetBuilding(site).ConstructionElapsed);
    }

    [Fact]
    public void BuildingsRecoverAfterTheRecoveryDelay()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _open);
        TestDamage.Deal(match, station, 100);

        Tick(match, 5 * TickRate.TicksPerSecond);
        Assert.Equal(100, match.GetBuilding(station).Hp);

        // 2% of 200 HP a second.
        Tick(match, 5 * TickRate.TicksPerSecond);
        Assert.Equal(120, match.GetBuilding(station).Hp);
    }

    internal static EntityId PlaceSite(Match match, SideId side = SideId.Cyan)
    {
        OrderOutcome outcome = TestMatches.Place(match, side, TestMatches.Station, _open);
        Assert.True(outcome.Succeeded, outcome.Rejection.ToString());
        return outcome.Created;
    }

    /// <summary>A Worker of the site's Side standing at <paramref name="at"/>, its Build order on the site queued for the next tick.</summary>
    internal static EntityId AddBuilder(Match match, EntityId site, Vector3 at)
    {
        SideId side = match.GetBuilding(site).Side;
        EntityId robot = match.SpawnRobot(side, TestMatches.Worker, at);
        match.Submit(side, MatchOrder.ForRobots(MatchOrderKind.Build, side, [robot], site));
        return robot;
    }

    internal static void Tick(Match match, int ticks)
    {
        TestMatches.RunTicks(match, ticks);
    }
}
