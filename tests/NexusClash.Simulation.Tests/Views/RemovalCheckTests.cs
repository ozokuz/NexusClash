using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Views;

/// <summary>
/// A viewer's removal check from its <see cref="MatchView"/> gives the reason the match would
/// refuse a Deconstruct, Cancel or Demolish with, so a Host and a Guest decide the same way.
/// </summary>
public sealed class RemovalCheckTests
{
    private static readonly MatchOrderKind[] _kinds = [MatchOrderKind.Deconstruct, MatchOrderKind.CancelDeconstruct, MatchOrderKind.Demolish];

    [Fact]
    public void TheViewRefusesWhatTheMatchRefusesForEveryBuildingAndViewer()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId hq = match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-12f, 0f, -12f));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-12f, 0f, 4f));
        EntityId enemyHq = match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(12f, 0f, 12f));
        EntityId raider = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, new Vector3(-12f, 0f, 10f));
        match.SetAmmo(raider, 10);
        match.Fog.Refresh();
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [raider], station).Succeeded);
        TestMatches.RunTicks(match, 29);

        AssertAgree(match, hq, station, enemyHq);
        Assert.Equal(OrderRejection.UnderAttack, Check(match, SideId.Cyan, MatchOrderKind.Demolish, station));
        Assert.Equal(OrderRejection.HqNeedsAnotherHq, Check(match, SideId.Cyan, MatchOrderKind.Deconstruct, hq));
        Assert.Equal(OrderRejection.CannotDemolishHq, Check(match, SideId.Cyan, MatchOrderKind.Demolish, hq));

        EntityId secondHq = match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-4f, 0f, -12f));
        match.Fog.Refresh();
        Assert.Equal(OrderRejection.None, Check(match, SideId.Cyan, MatchOrderKind.Deconstruct, hq));
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.ForBuilding(MatchOrderKind.Deconstruct, SideId.Cyan, hq)).Applied);

        AssertAgree(match, hq, secondHq, station, enemyHq);
        Assert.Equal(OrderRejection.AlreadyDeconstructing, Check(match, SideId.Cyan, MatchOrderKind.Deconstruct, hq));
        Assert.Equal(OrderRejection.HqNeedsAnotherHq, Check(match, SideId.Cyan, MatchOrderKind.Deconstruct, secondHq));
        Assert.Equal(OrderRejection.None, Check(match, SideId.Cyan, MatchOrderKind.CancelDeconstruct, hq));
    }

    private static OrderRejection Check(Match match, SideId issuer, MatchOrderKind kind, EntityId building) =>
        RemovalCheck.Of(Observer.Observe(match, Viewer.Of(issuer)), match.Definitions, issuer, kind, building);

    private static void AssertAgree(Match match, params EntityId[] buildings)
    {
        foreach (SideId issuer in new[] { SideId.Cyan, SideId.Orange })
        {
            foreach (EntityId building in buildings)
            {
                foreach (MatchOrderKind kind in _kinds)
                {
                    Assert.Equal(match.CheckRemoval(issuer, kind, building), Check(match, issuer, kind, building));
                }
            }
        }
    }
}
