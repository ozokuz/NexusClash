using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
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

        Assert.False(match.DamageBuilding(station, 50));

        BuildingState building = match.GetBuilding(station);
        Assert.Equal(150, building.Hp);
        Assert.Equal(5f, building.UnderAttackRemaining);
    }

    [Fact]
    public void ADestroyedBuildingLeavesAtTheRemovalPointAndThePathReopens()
    {
        Match match = TestMatches.OnFlatGround();
        Vector3 from = new(0f, 0f, 6f);
        Vector3 to = new(12f, 0f, 6f);
        float straight = PlacementTests.Length(match.Pathfinder.FindPath(from, to));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _open);

        Assert.True(match.DamageBuilding(station, 1000));
        Assert.Contains(match.Buildings, b => b.Id == station);
        Assert.False(match.GetBuilding(station).IsAlive);

        match.ApplyBuildingRemovals();

        Assert.False(match.TryGetBuilding(station, out _));
        Assert.False(match.Pathfinder.Obstacles.ContainsKey(station.Value));
        Assert.Equal(straight, PlacementTests.Length(match.Pathfinder.FindPath(from, to)), 2);
        Assert.Equal(PlacementRejection.None, match.CheckPlacement(SideId.Orange, TestMatches.Station, _open).Rejection);
    }

    [Fact]
    public void ADestroyedHqNoLongerCountsAsFinished()
    {
        Match match = TestMatches.OnGeneratedMap();

        match.DamageBuilding(match.StartingHqOf(SideId.Orange), 5000);

        Assert.Equal(0, match.CountFinishedHqs(SideId.Orange));
        Assert.Equal(1, match.CountFinishedHqs(SideId.Cyan));
    }

    [Fact]
    public void ASiteWithNoProgressIsRemovedAtOnceWithItsWholeCostBack()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = ConstructionTests.PlaceSite(match);

        Assert.True(match.BeginDeconstruct(site));

        Assert.True(match.GetBuilding(site).IsRemoved);
        Assert.Equal(new GoodAmounts(200, 100), TestMatches.GoodsOf(match, SideId.Cyan));
    }

    [Fact]
    public void AFinishedBuildingTakesHalfItsConstructionTimeAndRefundsHalfItsCost()
    {
        Match match = TestMatches.OnFlatGround();
        match.OverwriteGoods(SideId.Cyan, default);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _open);

        Assert.False(match.BeginDeconstruct(station));
        ConstructionTests.Tick(match, 5 * TickRate.TicksPerSecond - 2);
        Assert.True(match.GetBuilding(station).IsDeconstructing);
        ConstructionTests.Tick(match, 3);

        Assert.False(match.TryGetBuilding(station, out _));
        Assert.Equal(new GoodAmounts(25, 0), TestMatches.GoodsOf(match, SideId.Cyan));
    }

    [Fact]
    public void DamagePausesADeconstructAndCancellingCostsNothing()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _open);
        match.BeginDeconstruct(station);
        ConstructionTests.Tick(match, TickRate.TicksPerSecond);
        match.DamageBuilding(station, 10);
        float elapsed = match.GetBuilding(station).DeconstructElapsed;

        ConstructionTests.Tick(match, 2 * TickRate.TicksPerSecond);
        Assert.Equal(elapsed, match.GetBuilding(station).DeconstructElapsed);

        Assert.True(match.CancelDeconstruct(station));
        Assert.False(match.GetBuilding(station).IsDeconstructing);
        Assert.True(match.GetBuilding(station).IsOperational);
    }

    [Fact]
    public void LosingTheOtherHqCancelsAnHqDeconstruct()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId leaving = match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-8f, 0f, -8f));
        EntityId other = match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(8f, 0f, 8f));
        match.BeginDeconstruct(leaving);
        Assert.True(match.GetBuilding(leaving).IsDeconstructing);

        match.DamageBuilding(other, 5000);
        ConstructionTests.Tick(match, 1);

        Assert.False(match.GetBuilding(leaving).IsDeconstructing);
        Assert.True(match.GetBuilding(leaving).IsOperational);
    }
}
