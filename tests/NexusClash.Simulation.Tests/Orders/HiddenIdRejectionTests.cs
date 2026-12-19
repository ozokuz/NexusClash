using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Orders;

/// <summary>
/// An order naming an enemy its Side can't see is refused exactly as one naming an id nothing has,
/// so a Guest can't probe the fog with made-up ids.
/// </summary>
public sealed class HiddenIdRejectionTests
{
    private static readonly Vector3 _west = new(-12f, 0f, 0f);
    private static readonly Vector3 _east = new(12f, 0f, 0f);
    private static readonly EntityId _unused = new(9_999);

    [Fact]
    public void AnAttackOnAHiddenEnemyIsRefusedLikeOneOnNothing()
    {
        Match match = HiddenEnemyMatch(out EntityId combat, out EntityId hiddenRobot, out EntityId hiddenStation);

        OrderRejection onNothing = OrderTestMatches.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [combat], _unused).Rejection;

        Assert.NotEqual(OrderRejection.None, onNothing);
        Assert.Equal(onNothing, OrderTestMatches.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [combat], hiddenRobot).Rejection);
        Assert.Equal(onNothing, OrderTestMatches.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [combat], hiddenStation).Rejection);
    }

    [Fact]
    public void OrderingAHiddenEnemyRobotIsRefusedLikeOrderingNoRobot()
    {
        Match match = HiddenEnemyMatch(out _, out EntityId hiddenRobot, out _);

        OrderRejection noRobot = OrderTestMatches.Move(match, SideId.Cyan, [_unused], Vector3.Zero).Rejection;

        Assert.Equal(OrderRejection.NoRobots, noRobot);
        Assert.Equal(noRobot, OrderTestMatches.Move(match, SideId.Cyan, [hiddenRobot], Vector3.Zero).Rejection);
    }

    [Fact]
    public void SendingWorkersToAHiddenEnemyStationIsRefusedLikeSendingThemNowhere()
    {
        Match match = HiddenEnemyMatch(out _, out _, out EntityId hiddenStation);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west + new Vector3(0f, 0f, 2f));

        foreach (MatchOrderKind kind in new[] { MatchOrderKind.AssignWorker, MatchOrderKind.DeliverCargo, MatchOrderKind.Build })
        {
            OrderRejection nowhere = OrderTestMatches.Submit(match, kind, SideId.Cyan, [worker], _unused).Rejection;
            Assert.Equal(nowhere, OrderTestMatches.Submit(match, kind, SideId.Cyan, [worker], hiddenStation).Rejection);
        }
    }

    [Fact]
    public void AnOrderOnAHiddenEnemyBuildingIsRefusedLikeOneOnNoBuilding()
    {
        Match match = HiddenEnemyMatch(out _, out _, out EntityId hiddenStation);

        foreach (MatchOrderKind kind in new[] { MatchOrderKind.Deconstruct, MatchOrderKind.PauseAutomaticFactory, MatchOrderKind.EnqueueRobot })
        {
            OrderRejection onNothing = OrderTestMatches.OnBuilding(match, kind, SideId.Cyan, _unused).Rejection;
            Assert.Equal(onNothing, OrderTestMatches.OnBuilding(match, kind, SideId.Cyan, hiddenStation).Rejection);
        }
    }

    [Fact]
    public void AnEnemyInSightIsStillRefusedForWhatItIs()
    {
        Match match = HiddenEnemyMatch(out EntityId combat, out EntityId enemyRobot, out _);
        match.PlaceRobot(enemyRobot, _west + new Vector3(3f, 0f, 0f), 0f);
        match.Fog.Refresh();

        Assert.Equal(OrderRejection.NotOwned, OrderTestMatches.Move(match, SideId.Cyan, [enemyRobot], Vector3.Zero).Rejection);
        Assert.Equal(OrderRejection.None, OrderTestMatches.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [combat], enemyRobot).Rejection);
    }

    private static Match HiddenEnemyMatch(out EntityId combat, out EntityId hiddenRobot, out EntityId hiddenStation)
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        combat = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _west);
        match.SetAmmo(combat, 10);
        hiddenRobot = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _east);
        hiddenStation = match.AddBuilding(SideId.Orange, TestMatches.Station, _east + new Vector3(0f, 0f, 4f));
        match.Fog.Refresh();
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, hiddenRobot));
        Assert.False(match.Fog.HasDiscovered(SideId.Cyan, hiddenStation));
        return match;
    }
}
