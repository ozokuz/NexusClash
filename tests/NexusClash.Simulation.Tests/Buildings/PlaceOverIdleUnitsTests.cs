using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>
/// Placing a building over the Team's Idle Units (#54): they step off the footprint and its
/// clearance ring and the site appears at once, while enemies, busy Units and Units with nowhere
/// to go still block. Workers make no progress while a Unit stands on the footprint.
/// </summary>
public sealed class PlaceOverIdleUnitsTests
{
    /// <summary>A 3 by 3 cell Station on cells x 20-22, z 18-20 of 32 m of flat ground: x 4..7, z 2..5.</summary>
    private static readonly BuildPlacement _site = new(20, 18);

    private static readonly Vector3 _siteCenter = new(5.5f, 0f, 3.5f);

    [Fact]
    public void PlacingOverYourOwnIdleUnitSendsItOffTheFootprint()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _siteCenter);

        PlacementCheck check = match.CheckPlacement(SideId.Cyan, TestMatches.Station, _site);
        Assert.Equal(PlacementRejection.None, check.Rejection);
        Assert.Equal([unit], check.UnitsToMove);

        OrderOutcome outcome = TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site);
        Assert.True(outcome.Succeeded);
        Assert.True(match.GetBuilding(outcome.Created).IsUnderConstruction);

        Assert.True(TestMatches.RunUntil(match, () => !match.GetUnit(unit).Mover.IsMoving, 5f), "the Unit never stopped");
        AssertClearOfSite(match, unit);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        AssertClearOfSite(match, unit);
    }

    [Fact]
    public void PlacingOverAnAllysIdleUnitSendsItOffToo()
    {
        Match match = TestMatches.OnFlatGround(format: MatchFormat.TwoVsTwo);
        EntityId ally = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _siteCenter);

        Assert.Equal([ally], match.CheckPlacement(SideId.Cyan, TestMatches.Station, _site).UnitsToMove);
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => !match.GetUnit(ally).Mover.IsMoving, 5f), "the ally's Unit never stopped");
        AssertClearOfSite(match, ally);
    }

    [Fact]
    public void AnIdleUnitInTheClearanceRingStepsOff()
    {
        Match match = TestMatches.OnFlatGround();
        // 0.3 m past the footprint's east edge: within a Worker's radius plus the ring.
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(7.3f, 0f, 3.5f));

        Assert.Equal([unit], match.CheckPlacement(SideId.Cyan, TestMatches.Station, _site).UnitsToMove);
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => !match.GetUnit(unit).Mover.IsMoving, 5f), "the Unit never stopped");
        AssertClearOfSite(match, unit);
    }

    [Fact]
    public void AnEnemyUnitOnTheFootprintStillBlocks()
    {
        Match match = TestMatches.OnFlatGround();
        match.SpawnUnit(SideId.Orange, TestMatches.Worker, _siteCenter);

        PlacementCheck check = match.CheckPlacement(SideId.Cyan, TestMatches.Station, _site);

        Assert.Equal(PlacementRejection.BlockedByUnit, check.Rejection);
        Assert.Empty(check.UnitsToMove);
        Assert.Equal(OrderRejection.BlockedByUnit, TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site).Rejection);
    }

    [Fact]
    public void YourOwnUnitCarryingOutAnOrderStillBlocks()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId idle = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _siteCenter + new Vector3(-1f, 0f, 0f));
        EntityId busy = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _siteCenter + new Vector3(1f, 0f, 0f));
        Assert.True(TestOrders.Move(match, [busy], new Vector3(5.5f, 0f, 14f)).Succeeded);

        PlacementCheck check = match.CheckPlacement(SideId.Cyan, TestMatches.Station, _site);

        Assert.True(match.IsUnitIdle(idle));
        Assert.Equal(PlacementRejection.BlockedByUnit, check.Rejection);
        Assert.Equal(OrderRejection.BlockedByUnit, TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site).Rejection);
        Assert.False(match.GetUnit(idle).Mover.IsMoving);
    }

    [Fact]
    public void AnIdleUnitWithNowhereToGoBlocks()
    {
        Match match = TestMatches.OnFlatGround();
        // Eight Stations stand flush round the site's cells: the Unit inside can't get out.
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

        EntityId unit = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _siteCenter);

        Assert.Equal(PlacementRejection.BlockedByUnit, match.CheckPlacement(SideId.Cyan, TestMatches.Station, _site).Rejection);
        Assert.Equal(OrderRejection.BlockedByUnit, TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site).Rejection);
        Assert.False(match.GetUnit(unit).Mover.IsMoving);
    }

    [Fact]
    public void WorkersWaitWhileAUnitStandsOnTheFootprint()
    {
        Match match = TestMatches.OnFlatGround();
        // Staged: an enemy stands on the site, as one hidden by the fog could when it was placed.
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _siteCenter);
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.Station, _site, underConstruction: true);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _siteCenter + new Vector3(0f, 0f, -3f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], site).Succeeded);

        TestMatches.RunTicks(match, 4 * TickRate.TicksPerSecond);
        Assert.Equal(BuilderPhase.Building, match.GetUnit(worker).Builder!.Phase);
        Assert.Equal(0f, match.GetBuilding(site).ConstructionElapsed);

        TestDamage.Destroy(match, enemy, from: _siteCenter + new Vector3(0f, 0f, 6f));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.True(match.GetBuilding(site).ConstructionElapsed > 0f, "the Worker made no progress once the footprint was clear");
    }

    [Fact]
    public void AnOrderGivenWhileSteppingOffWins()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _siteCenter);
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site).Succeeded);
        Assert.True(match.GetUnit(unit).Mover.IsSteppingAside);

        Vector3 there = new(-8f, 0f, -8f);
        Assert.True(TestOrders.Move(match, [unit], there).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetUnit(unit).Mover.IsMoving, 10f), "the Unit never arrived");

        Assert.True(UnitMoverDistance(match.GetUnit(unit).Position, there) < 1f, $"the Unit stopped at {match.GetUnit(unit).Position}, not where its Order sent it");
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.False(match.GetUnit(unit).Mover.IsMoving);
    }

    [Fact]
    public void AWorkerOrderedToBuildTheSiteItStandsOnStepsOffAndBuildsIt()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _siteCenter);
        OrderOutcome placed = TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site);
        Assert.True(placed.Succeeded);

        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], placed.Created).Succeeded);

        Assert.True(
            TestMatches.RunUntil(match, () => match.GetBuilding(placed.Created).ConstructionElapsed > 0f, 8f),
            $"the Worker stood at {match.GetUnit(worker).Position} in state {match.GetUnit(worker).Builder!.Phase} and never built");
        AssertClearOfFootprint(match, worker);
    }

    [Fact]
    public void AnIdleUnitFoundOnASiteLaterIsSentOff()
    {
        Match match = TestMatches.OnFlatGround();
        // Staged: the Unit became Idle on the site after it was placed, as one whose Order won would.
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _siteCenter);
        match.AddBuilding(SideId.Cyan, TestMatches.Station, _site, underConstruction: true);

        TestMatches.RunTicks(match, 1);
        Assert.True(match.GetUnit(unit).Mover.IsSteppingAside);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetUnit(unit).Mover.IsMoving, 5f), "the Unit never stopped");
        AssertClearOfSite(match, unit);
    }

    [Fact]
    public void SeveralUnitsStepOffToDistinctPlaces()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId[] units =
        [
            match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _siteCenter + new Vector3(-0.8f, 0f, -0.8f)),
            match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _siteCenter + new Vector3(0.8f, 0f, -0.8f)),
            match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _siteCenter + new Vector3(-0.8f, 0f, 0.8f)),
            match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _siteCenter + new Vector3(0.8f, 0f, 0.8f)),
            match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, _siteCenter),
        ];

        Assert.Equal(units, match.CheckPlacement(SideId.Cyan, TestMatches.Station, _site).UnitsToMove);
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _site).Succeeded);
        Vector3[] places = [.. units.Select(id => match.GetUnit(id).Mover.Destination)];

        Assert.True(TestMatches.RunUntil(match, () => units.All(id => !match.GetUnit(id).Mover.IsMoving), 8f), "the Units never all stopped");
        for (int i = 0; i < places.Length; i++)
        {
            AssertClearOfSite(match, units[i]);
            for (int j = i + 1; j < places.Length; j++)
            {
                Assert.True(UnitMoverDistance(places[i], places[j]) > 0.5f, $"Units {units[i].Value} and {units[j].Value} were sent to {places[i]} and {places[j]}");
            }
        }
    }

    private static float UnitMoverDistance(Vector3 a, Vector3 b) => SimMath.Length(new Vector2(a.X - b.X, a.Z - b.Z));

    /// <summary>Asserts Unit <paramref name="id"/>'s centre stands off the site's footprint.</summary>
    private static void AssertClearOfFootprint(Match match, EntityId id)
    {
        Vector3 at = match.GetUnit(id).Position;
        Assert.False(SimMath.Abs(at.X - _siteCenter.X) < 1.5f && SimMath.Abs(at.Z - _siteCenter.Z) < 1.5f, $"Unit {id.Value} stands on the footprint at {at}");
    }

    /// <summary>Asserts Unit <paramref name="id"/> stands clear of the site's footprint and its clearance ring.</summary>
    private static void AssertClearOfSite(Match match, EntityId id)
    {
        UnitState unit = match.GetUnit(id);
        float reach = unit.Radius + match.Definitions.Rules.PlacementUnitClearancePadding;
        float dx = SimMath.Abs(unit.Position.X - _siteCenter.X) - 1.5f;
        float dz = SimMath.Abs(unit.Position.Z - _siteCenter.Z) - 1.5f;
        float outside = SimMath.Length(new Vector2(SimMath.Max(dx, 0f), SimMath.Max(dz, 0f)));
        Assert.True(outside > reach, $"Unit {id.Value} stands at {unit.Position}, {outside:0.00} m off the footprint, within its {reach:0.00} m ring");
    }
}
