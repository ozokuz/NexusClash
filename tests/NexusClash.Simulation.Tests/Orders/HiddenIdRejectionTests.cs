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
        Match match = HiddenEnemyMatch(out EntityId combat, out EntityId hiddenUnit, out EntityId hiddenStation);

        OrderRejection onNothing = TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [combat], _unused).Rejection;

        Assert.NotEqual(OrderRejection.None, onNothing);
        Assert.Equal(onNothing, TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [combat], hiddenUnit).Rejection);
        Assert.Equal(onNothing, TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [combat], hiddenStation).Rejection);
    }

    [Fact]
    public void OrderingAHiddenEnemyUnitIsRefusedLikeOrderingNoUnit()
    {
        Match match = HiddenEnemyMatch(out _, out EntityId hiddenUnit, out _);

        OrderRejection noUnit = TestOrders.Move(match, SideId.Cyan, [_unused], Vector3.Zero).Rejection;

        Assert.Equal(OrderRejection.NoUnits, noUnit);
        Assert.Equal(noUnit, TestOrders.Move(match, SideId.Cyan, [hiddenUnit], Vector3.Zero).Rejection);
    }

    [Fact]
    public void SendingWorkersToAHiddenEnemyStationIsRefusedLikeSendingThemNowhere()
    {
        Match match = HiddenEnemyMatch(out _, out _, out EntityId hiddenStation);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _west + new Vector3(0f, 0f, 2f));

        foreach (MatchOrderKind kind in new[] { MatchOrderKind.AssignWorker, MatchOrderKind.DeliverCargo, MatchOrderKind.Build })
        {
            OrderRejection nowhere = TestOrders.Submit(match, kind, SideId.Cyan, [worker], _unused).Rejection;
            Assert.Equal(nowhere, TestOrders.Submit(match, kind, SideId.Cyan, [worker], hiddenStation).Rejection);
        }
    }

    [Fact]
    public void AnOrderOnAHiddenEnemyBuildingIsRefusedLikeOneOnNoBuilding()
    {
        Match match = HiddenEnemyMatch(out _, out _, out EntityId hiddenStation);

        foreach (MatchOrderKind kind in new[] { MatchOrderKind.Deconstruct, MatchOrderKind.PauseAutomaticFactory, MatchOrderKind.SwitchRecipe, MatchOrderKind.EnqueueUnit })
        {
            OrderRejection onNothing = TestOrders.OnBuilding(match, kind, SideId.Cyan, _unused).Rejection;
            Assert.Equal(onNothing, TestOrders.OnBuilding(match, kind, SideId.Cyan, hiddenStation).Rejection);
        }
    }

    [Fact]
    public void AnEnemyInSightIsStillRefusedForWhatItIs()
    {
        Match match = HiddenEnemyMatch(out EntityId combat, out EntityId enemyUnit, out _);
        TestOrders.WalkTo(match, enemyUnit, _west + new Vector3(3f, 0f, 0f));

        Assert.Equal(OrderRejection.NotOwned, TestOrders.Move(match, SideId.Cyan, [enemyUnit], Vector3.Zero).Rejection);
        Assert.Equal(OrderRejection.None, TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [combat], enemyUnit).Rejection);
    }

    private static Match HiddenEnemyMatch(out EntityId combat, out EntityId hiddenUnit, out EntityId hiddenStation)
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        combat = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, _west);
        match.SetAmmo(combat, 10);
        hiddenUnit = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _east);
        hiddenStation = match.AddBuilding(SideId.Orange, TestMatches.Station, _east + new Vector3(0f, 0f, 4f));
        match.Fog.Refresh();
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, hiddenUnit));
        Assert.False(match.Fog.HasDiscovered(SideId.Cyan, hiddenStation));
        return match;
    }
}
