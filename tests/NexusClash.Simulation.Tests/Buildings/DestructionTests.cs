using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>Destruction and Deconstruct: HP changes at once; the building and its footprint leave at the removal point.</summary>
public sealed class DestructionTests
{
    private static readonly Vector3 _open = new(6f, 0f, 6f);

    [Fact]
    public void DamageChangesHpAtOnceAndOpensTheUnderAttackWindow()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _open);

        TestDamage.Deal(match, station, 50);

        BuildingState building = match.GetBuilding(station);
        Assert.True(building.IsAlive);
        Assert.Equal(150, building.Hp);
        // The Striker leaves in the tick after the last hit, which takes one tick off the window.
        Assert.Equal(5f - TickRate.TickSeconds, building.UnderAttackRemaining, 4);
    }

    [Fact]
    public void ADestroyedBuildingLeavesAtTheRemovalPointAndThePathReopens()
    {
        Match match = TestMatches.OnFlatGround();
        Vector3 from = new(0f, 0f, 6f);
        Vector3 to = new(12f, 0f, 6f);
        float straight = PlacementTests.Length(match.Pathfinder.FindPath(from, to));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _open);

        TickResult destroyed = TestDamage.Destroy(match, station, from: new Vector3(6f, 0f, 11f));

        Assert.Contains(destroyed.Events, e => e is EntityDestroyed gone && gone.Entity == station);
        Assert.False(match.TryGetBuilding(station, out _));
        Assert.False(match.Pathfinder.Footprints.ContainsKey(station));
        Assert.Equal(straight, PlacementTests.Length(match.Pathfinder.FindPath(from, to)), 2);
        Assert.Equal(PlacementRejection.None, match.CheckPlacement(SideId.Orange, TestMatches.Station, _open).Rejection);
    }

    [Fact]
    public void ADestroyedHqNoLongerCountsAsFinished()
    {
        Match match = TestMatches.OnGeneratedMap();

        TestDamage.Destroy(match, match.StartingHqOf(SideId.Orange));

        Assert.Equal(0, TestMatches.FinishedHqsOf(match, SideId.Orange));
        Assert.Equal(1, TestMatches.FinishedHqsOf(match, SideId.Cyan));
    }

    [Fact]
    public void ASiteWithNoProgressIsRemovedAtOnceWithItsWholeCostBack()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = ConstructionTests.PlaceSite(match);

        Assert.True(Deconstruct(match, site).Succeeded);

        Assert.False(match.TryGetBuilding(site, out _));
        Assert.Equal(ShippedGoods.Of(200, 100), TestMatches.GoodsOf(match, SideId.Cyan));
    }

    [Fact]
    public void AFinishedBuildingTakesHalfItsConstructionTimeAndRefundsHalfItsCost()
    {
        Match match = TestMatches.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, default);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _open);

        // The order's own tick is the first of the 5 s.
        Assert.True(Deconstruct(match, station).Succeeded);
        ConstructionTests.Tick(match, 5 * TickRate.TicksPerSecond - 3);
        Assert.True(match.GetBuilding(station).IsDeconstructing);
        ConstructionTests.Tick(match, 3);

        Assert.False(match.TryGetBuilding(station, out _));
        Assert.Equal(ShippedGoods.Of(25, 0), TestMatches.GoodsOf(match, SideId.Cyan));
    }

    [Fact]
    public void DamagePausesADeconstructAndCancellingCostsNothing()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _open);
        Deconstruct(match, station);
        ConstructionTests.Tick(match, TickRate.TicksPerSecond);
        TestDamage.Deal(match, station, 10);
        float elapsed = match.GetBuilding(station).DeconstructElapsed;

        ConstructionTests.Tick(match, 2 * TickRate.TicksPerSecond);
        Assert.Equal(elapsed, match.GetBuilding(station).DeconstructElapsed);

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.CancelDeconstruct, station).Succeeded);
        Assert.False(match.GetBuilding(station).IsDeconstructing);
        Assert.True(match.GetBuilding(station).IsOperational);
    }

    [Fact]
    public void LosingTheOtherHqCancelsAnHqDeconstruct()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId leaving = match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-8f, 0f, -8f));
        EntityId other = match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(8f, 0f, 8f));
        Deconstruct(match, leaving);
        Assert.True(match.GetBuilding(leaving).IsDeconstructing);

        TestDamage.Destroy(match, other);
        ConstructionTests.Tick(match, 1);

        Assert.False(match.GetBuilding(leaving).IsDeconstructing);
        Assert.True(match.GetBuilding(leaving).IsOperational);
    }

    private static OrderOutcome Deconstruct(Match match, EntityId building) =>
        TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, building);
}
