using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>
/// The placement preview a viewer runs from its <see cref="MatchView"/> alone (a LAN Guest runs no
/// match): it answers as the match would where the view knows enough, and never names what the
/// view hides.
/// </summary>
public sealed class PlacementPreviewTests
{
    private static readonly Vector3 _west = new(-10f, 0f, 0f);

    [Fact]
    public void OpenGroundInSightIsFreeAsTheMatchSays()
    {
        Match match = Seen();
        Vector3 spot = _west + new Vector3(0f, 0f, 5f);

        AssertAgrees(match, spot, PlacementRejection.None);
    }

    [Fact]
    public void GroundOutOfSightIsInTheFog()
    {
        Match match = Seen();

        AssertAgrees(match, new Vector3(10f, 0f, 10f), PlacementRejection.InFogOfWar);
    }

    [Fact]
    public void ASeenRobotOrBuildingBlocksByName()
    {
        Match match = Seen();
        match.SpawnRobot(SideId.Orange, TestMatches.Worker, _west + new Vector3(4f, 0f, 0f));
        match.AddBuilding(SideId.Cyan, TestMatches.Station, _west + new Vector3(0f, 0f, -6f));
        TestMatches.RunTicks(match, 1);

        AssertAgrees(match, _west + new Vector3(4f, 0f, 0f), PlacementRejection.BlockedByRobot);
        AssertAgrees(match, _west + new Vector3(0f, 0f, -6f), PlacementRejection.BlockedByBuilding);
    }

    [Fact]
    public void WithoutTheGoodsItCannotBeAfforded()
    {
        Match match = Seen();
        TestMatches.SetGoods(match, SideId.Cyan, default);
        TestMatches.RunTicks(match, 1);

        AssertAgrees(match, _west + new Vector3(0f, 0f, 5f), PlacementRejection.InsufficientResources);
    }

    [Fact]
    public void AnEnemyOutOfSightNeverBlocksByName()
    {
        Match match = Seen();
        Vector3 hidden = new(10f, 0f, -10f);
        match.SpawnRobot(SideId.Orange, TestMatches.Worker, hidden);
        TestMatches.RunTicks(match, 1);

        PlacementCheck preview = Preview(match, hidden);

        Assert.NotEqual(PlacementRejection.BlockedByRobot, preview.Rejection);
    }

    [Fact]
    public void YourIdleRobotIsToMoveAndABusyOneBlocksAsTheMatchSays()
    {
        Match match = Seen();
        Vector3 spot = _west + new Vector3(0f, 0f, 5f);
        EntityId idle = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, spot);
        TestMatches.RunTicks(match, 1);

        AssertAgrees(match, spot, PlacementRejection.None);
        Assert.Equal([idle], match.CheckPlacement(SideId.Cyan, TestMatches.Station, spot).RobotsToMove);
        Assert.Equal([idle], Preview(match, spot).RobotsToMove);

        Assert.True(TestOrders.Move(match, [idle], spot + new Vector3(0f, 0f, 8f)).Succeeded);

        AssertAgrees(match, spot, PlacementRejection.BlockedByRobot);
        Assert.Empty(Preview(match, spot).RobotsToMove);
    }

    /// <summary>A match in which Cyan's Worker sees the ground around <see cref="_west"/>, with Goods to build.</summary>
    private static Match Seen()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
        TestMatches.RunTicks(match, 1);
        return match;
    }

    private static PlacementCheck Preview(Match match, Vector3 at) =>
        PlacementPreview.Check(Observer.Observe(match, Viewer.Of(SideId.Cyan)), match.Definitions, match.Settings, SideId.Cyan, TestMatches.Station, at);

    private static void AssertAgrees(Match match, Vector3 at, PlacementRejection expected)
    {
        Assert.Equal(expected, match.CheckPlacement(SideId.Cyan, TestMatches.Station, at).Rejection);
        Assert.Equal(expected, Preview(match, at).Rejection);
    }
}
