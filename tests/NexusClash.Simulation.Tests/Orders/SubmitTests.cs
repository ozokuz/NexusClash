using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Orders;

/// <summary>What every order goes through: the issuer's checks, the tag, and the tick's applied orders and outcomes.</summary>
public sealed class SubmitTests
{
    private static readonly Vector3 _from = new(-8f, 0f, -8f);
    private static readonly Vector3 _to = new(8f, 0f, 8f);

    [Fact]
    public void AnOrderFromAnotherSideThanItsOwnIsNotOwned()
    {
        // The same order a Host gives, sent by a Guest playing Orange, is refused: the issuer, not the order, decides.
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _from);
        MatchOrder order = MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [robot.Value], _to, -1f, 0.5f);

        Assert.Equal(OrderRejection.NotOwned, match.Submit(SideId.Orange, order).Rejection);
        Assert.Equal(OrderRejection.NotOwned, match.Submit(SideId.Orange, order with { Side = SideId.Orange }).Rejection);
        Assert.Equal(OrderRejection.None, match.Submit(SideId.Cyan, order).Rejection);
    }

    [Fact]
    public void NoOrderIsTakenAfterTheMatchEndsOrFromADefeatedSide()
    {
        Match match = TestMatches.OnFlatGround();
        FakeOrderQueries result = new();
        match.OrderQueries = result;
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _from);

        result.Defeated.Add(SideId.Cyan);
        Assert.Equal(OrderRejection.SideDefeated, OrderTestMatches.Move(match, SideId.Cyan, [robot], _to).Rejection);
        Assert.Equal(OrderRejection.SideDefeated, match.Submit(SideId.Cyan, MatchOrder.Surrender(SideId.Cyan)).Rejection);

        result.HasMatchEnded = true;
        Assert.Equal(OrderRejection.MatchEnded, OrderTestMatches.Move(match, SideId.Orange, [robot], _to).Rejection);
    }

    [Fact]
    public void AnOrderWithNoLiveRobotsIsRefused()
    {
        Match match = TestMatches.OnFlatGround();

        Assert.Equal(OrderRejection.NoRobots, OrderTestMatches.Move(match, SideId.Cyan, [new EntityId(99)], _to).Rejection);
    }

    [Fact]
    public void TheOutcomeCarriesTheTagBack()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _from);

        OrderOutcome outcome = OrderTestMatches.Submit(match, MatchOrderKind.SetAutoRearm, SideId.Cyan, [robot], tag: 41);

        Assert.Equal(new OrderTag(41), outcome.Tag);
        Assert.Equal(MatchOrderKind.SetAutoRearm, outcome.Kind);
    }

    [Fact]
    public void TheTickReturnsAppliedOrdersWithTheirPhaseAndEveryOutcome()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _from);
        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _to);
        MatchOrder playerMove = MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [robot.Value], _to, -1f, 0.5f);
        MatchOrder refused = MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [enemy.Value], _to, -1f, 0.5f);
        MatchOrder botMove = MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Orange, [enemy.Value], _from, -1f, 0.5f);

        match.Submit(SideId.Cyan, playerMove, new OrderTag(1));
        match.Submit(SideId.Cyan, refused, new OrderTag(2));
        match.RunSidePhase(matchEnded: false);
        match.Submit(SideId.Orange, botMove, new OrderTag(3), MatchOrderPhase.Bots);
        match.RunMovementPhase();
        TickResult result = match.AdvanceTick();

        Assert.Equal(0, result.Tick);
        Assert.Equal([new AppliedOrder(0, MatchOrderPhase.BetweenTicks, playerMove), new AppliedOrder(0, MatchOrderPhase.Bots, botMove)], result.Applied);
        Assert.Equal([1u, 2u, 3u], result.Outcomes.Select(o => o.Tag.Value));
        Assert.Equal(OrderRejection.NotOwned, result.Outcomes[1].Rejection);
        Assert.Empty(match.AdvanceTick().Applied);
    }

    [Fact]
    public void ARefusedOrderIsNotAppliedAndRaisesNothing()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _to);
        int applied = 0;
        match.OrderApplied += _ => applied++;

        OrderOutcome outcome = OrderTestMatches.Move(match, SideId.Cyan, [enemy], _from);

        Assert.False(outcome.Applied);
        Assert.Equal(0, applied);
        Assert.True(match.IsRobotIdle(enemy));
    }

    [Fact]
    public void SurrenderIsAcceptedForTheGameToApply()
    {
        Match match = TestMatches.OnFlatGround();

        Assert.True(match.Submit(SideId.Orange, MatchOrder.Surrender(SideId.Orange)).Succeeded);
    }
}
