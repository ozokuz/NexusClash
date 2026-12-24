using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>
/// Placing a building over the Team's Idle Robots (#54): they step off the footprint and its
/// clearance ring and the site appears at once, while enemies, busy Robots and Robots with nowhere
/// to go still block. Workers make no progress while a Robot stands on the footprint.
/// </summary>
public sealed class PlaceOverIdleRobotsTests
{
    /// <summary>A 3 by 3 cell Station on cells x 20-22, z 18-20 of 32 m of flat ground: x 4..7, z 2..5.</summary>
    private static readonly BuildPlacement _site = new(20, 18);

    private static readonly Vector3 _siteCenter = new(5.5f, 0f, 3.5f);

    [Fact]
    public void PlacingOverYourOwnIdleRobotSendsItOffTheFootprint()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _siteCenter);

        PlacementCheck check = match.CheckPlacement(SideId.Cyan, TestMatches.Station, _site);
        Assert.Equal(PlacementRejection.None, check.Rejection);
        Assert.Equal([robot], check.RobotsToMove);

        OrderOutcome outcome = TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site);
        Assert.True(outcome.Succeeded);
        Assert.True(match.GetBuilding(outcome.Created).IsUnderConstruction);

        Assert.True(TestMatches.RunUntil(match, () => !match.GetRobot(robot).Mover.IsMoving, 5f), "the Robot never stopped");
        AssertClearOfSite(match, robot);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        AssertClearOfSite(match, robot);
    }

    [Fact]
    public void PlacingOverAnAllysIdleRobotSendsItOffToo()
    {
        Match match = TestMatches.OnFlatGround(format: MatchFormat.TwoVsTwo);
        EntityId ally = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _siteCenter);

        Assert.Equal([ally], match.CheckPlacement(SideId.Cyan, TestMatches.Station, _site).RobotsToMove);
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => !match.GetRobot(ally).Mover.IsMoving, 5f), "the ally's Robot never stopped");
        AssertClearOfSite(match, ally);
    }

    [Fact]
    public void AnIdleRobotInTheClearanceRingStepsOff()
    {
        Match match = TestMatches.OnFlatGround();
        // 0.3 m past the footprint's east edge: within a Worker's radius plus the ring.
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(7.3f, 0f, 3.5f));

        Assert.Equal([robot], match.CheckPlacement(SideId.Cyan, TestMatches.Station, _site).RobotsToMove);
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => !match.GetRobot(robot).Mover.IsMoving, 5f), "the Robot never stopped");
        AssertClearOfSite(match, robot);
    }

    [Fact]
    public void AnEnemyRobotOnTheFootprintStillBlocks()
    {
        Match match = TestMatches.OnFlatGround();
        match.SpawnRobot(SideId.Orange, TestMatches.Worker, _siteCenter);

        PlacementCheck check = match.CheckPlacement(SideId.Cyan, TestMatches.Station, _site);

        Assert.Equal(PlacementRejection.BlockedByRobot, check.Rejection);
        Assert.Empty(check.RobotsToMove);
        Assert.Equal(OrderRejection.BlockedByRobot, TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site).Rejection);
    }

    [Fact]
    public void YourOwnRobotCarryingOutAnOrderStillBlocks()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId idle = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _siteCenter + new Vector3(-1f, 0f, 0f));
        EntityId busy = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _siteCenter + new Vector3(1f, 0f, 0f));
        Assert.True(TestOrders.Move(match, [busy], new Vector3(5.5f, 0f, 14f)).Succeeded);

        PlacementCheck check = match.CheckPlacement(SideId.Cyan, TestMatches.Station, _site);

        Assert.True(match.IsRobotIdle(idle));
        Assert.Equal(PlacementRejection.BlockedByRobot, check.Rejection);
        Assert.Equal(OrderRejection.BlockedByRobot, TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site).Rejection);
        Assert.False(match.GetRobot(idle).Mover.IsMoving);
    }

    [Fact]
    public void AnIdleRobotWithNowhereToGoBlocks()
    {
        Match match = TestMatches.OnFlatGround();
        // Eight Stations stand flush round the site's cells: the Robot inside can't get out.
        for (int x = -1; x <= 1; x++)
        {
            for (int z = -1; z <= 1; z++)
            {
                if (x != 0 || z != 0)
                {
                    match.AddBuilding(SideId.Cyan, TestMatches.Station, new BuildPlacement(_site.GridX + (3 * x), _site.GridZ + (3 * z)));
                }
            }
        }

        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _siteCenter);

        Assert.Equal(PlacementRejection.BlockedByRobot, match.CheckPlacement(SideId.Cyan, TestMatches.Station, _site).Rejection);
        Assert.Equal(OrderRejection.BlockedByRobot, TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site).Rejection);
        Assert.False(match.GetRobot(robot).Mover.IsMoving);
    }

    [Fact]
    public void WorkersWaitWhileARobotStandsOnTheFootprint()
    {
        Match match = TestMatches.OnFlatGround();
        // Staged: an enemy stands on the site, as one hidden by the fog could when it was placed.
        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _siteCenter);
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.Station, _site, underConstruction: true);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _siteCenter + new Vector3(0f, 0f, -3f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], site).Succeeded);

        TestMatches.RunTicks(match, 4 * TickRate.TicksPerSecond);
        Assert.Equal(BuilderPhase.Building, match.GetRobot(worker).Builder!.Phase);
        Assert.Equal(0f, match.GetBuilding(site).ConstructionElapsed);

        TestDamage.Destroy(match, enemy, from: _siteCenter + new Vector3(0f, 0f, 6f));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.True(match.GetBuilding(site).ConstructionElapsed > 0f, "the Worker made no progress once the footprint was clear");
    }

    [Fact]
    public void AnOrderGivenWhileSteppingOffWins()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _siteCenter);
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site).Succeeded);
        Assert.True(match.GetRobot(robot).Mover.IsSteppingAside);

        Vector3 there = new(-8f, 0f, -8f);
        Assert.True(TestOrders.Move(match, [robot], there).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetRobot(robot).Mover.IsMoving, 10f), "the Robot never arrived");

        Assert.True(RobotMoverDistance(match.GetRobot(robot).Position, there) < 1f, $"the Robot stopped at {match.GetRobot(robot).Position}, not where its Order sent it");
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.False(match.GetRobot(robot).Mover.IsMoving);
    }

    [Fact]
    public void AWorkerOrderedToBuildTheSiteItStandsOnStepsOffAndBuildsIt()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _siteCenter);
        OrderOutcome placed = TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site);
        Assert.True(placed.Succeeded);

        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], placed.Created).Succeeded);

        Assert.True(
            TestMatches.RunUntil(match, () => match.GetBuilding(placed.Created).ConstructionElapsed > 0f, 8f),
            $"the Worker stood at {match.GetRobot(worker).Position} in state {match.GetRobot(worker).Builder!.Phase} and never built");
        AssertClearOfFootprint(match, worker);
    }

    [Fact]
    public void AnIdleRobotFoundOnASiteLaterIsSentOff()
    {
        Match match = TestMatches.OnFlatGround();
        // Staged: the Robot became Idle on the site after it was placed, as one whose Order won would.
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _siteCenter);
        match.AddBuilding(SideId.Cyan, TestMatches.Station, _site, underConstruction: true);

        TestMatches.RunTicks(match, 1);
        Assert.True(match.GetRobot(robot).Mover.IsSteppingAside);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetRobot(robot).Mover.IsMoving, 5f), "the Robot never stopped");
        AssertClearOfSite(match, robot);
    }

    [Fact]
    public void SeveralRobotsStepOffToDistinctPlaces()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId[] robots =
        [
            match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _siteCenter + new Vector3(-0.8f, 0f, -0.8f)),
            match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _siteCenter + new Vector3(0.8f, 0f, -0.8f)),
            match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _siteCenter + new Vector3(-0.8f, 0f, 0.8f)),
            match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _siteCenter + new Vector3(0.8f, 0f, 0.8f)),
            match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _siteCenter),
        ];

        Assert.Equal(robots, match.CheckPlacement(SideId.Cyan, TestMatches.Station, _site).RobotsToMove);
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site).Succeeded);
        Vector3[] places = [.. robots.Select(id => match.GetRobot(id).Mover.Destination)];

        Assert.True(TestMatches.RunUntil(match, () => robots.All(id => !match.GetRobot(id).Mover.IsMoving), 8f), "the Robots never all stopped");
        for (int i = 0; i < places.Length; i++)
        {
            AssertClearOfSite(match, robots[i]);
            for (int j = i + 1; j < places.Length; j++)
            {
                Assert.True(RobotMoverDistance(places[i], places[j]) > 0.5f, $"Robots {robots[i].Value} and {robots[j].Value} were sent to {places[i]} and {places[j]}");
            }
        }
    }

    private static float RobotMoverDistance(Vector3 a, Vector3 b) => SimMath.Length(new Vector2(a.X - b.X, a.Z - b.Z));

    /// <summary>Asserts Robot <paramref name="id"/>'s centre stands off the site's footprint.</summary>
    private static void AssertClearOfFootprint(Match match, EntityId id)
    {
        Vector3 at = match.GetRobot(id).Position;
        Assert.False(SimMath.Abs(at.X - _siteCenter.X) < 1.5f && SimMath.Abs(at.Z - _siteCenter.Z) < 1.5f, $"Robot {id.Value} stands on the footprint at {at}");
    }

    /// <summary>Asserts Robot <paramref name="id"/> stands clear of the site's footprint and its clearance ring.</summary>
    private static void AssertClearOfSite(Match match, EntityId id)
    {
        RobotState robot = match.GetRobot(id);
        float reach = robot.Radius + match.Definitions.Rules.PlacementRobotClearancePadding;
        float dx = SimMath.Abs(robot.Position.X - _siteCenter.X) - 1.5f;
        float dz = SimMath.Abs(robot.Position.Z - _siteCenter.Z) - 1.5f;
        float outside = SimMath.Length(new Vector2(SimMath.Max(dx, 0f), SimMath.Max(dz, 0f)));
        Assert.True(outside > reach, $"Robot {id.Value} stands at {robot.Position}, {outside:0.00} m off the footprint, within its {reach:0.00} m ring");
    }
}
