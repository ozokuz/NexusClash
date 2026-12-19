using System.Linq;
using System.Numerics;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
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
        var order = MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [robot.Value], _to, -1f, 0.5f);

        Assert.Equal(OrderRejection.NotOwned, TestMatches.Order(match, SideId.Orange, order).Rejection);
        Assert.Equal(OrderRejection.NotOwned, TestMatches.Order(match, SideId.Orange, order with { Side = SideId.Orange }).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, order).Rejection);
    }

    [Fact]
    public void NoOrderIsTakenFromADefeatedSideOrAfterTheMatchEnds()
    {
        Match match = new(
            new MatchStartSettings(MatchFormat.FreeForAllThree, 7), TestMatches.Definitions(), new DotRecastPathfinder(MapTerrain.CreateFlat(32, 32)));
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _from);

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.Surrender(SideId.Cyan)).Succeeded);
        Assert.True(match.IsDefeated(SideId.Cyan));
        Assert.Equal(OrderRejection.SideDefeated, OrderTestMatches.Move(match, SideId.Cyan, [robot], _to).Rejection);
        Assert.Equal(OrderRejection.SideDefeated, TestMatches.Order(match, SideId.Cyan, MatchOrder.Surrender(SideId.Cyan)).Rejection);

        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.Surrender(SideId.Orange)).Succeeded);
        Assert.True(match.Outcome.IsOver);
        Assert.Equal(OrderRejection.MatchEnded, TestMatches.Order(match, SideId.Lime, MatchOrder.Surrender(SideId.Lime)).Rejection);
    }

    [Theory]
    [InlineData(float.NaN, 0f, -1f, 0.5f)]
    [InlineData(float.PositiveInfinity, 0f, -1f, 0.5f)]
    [InlineData(10_000f, 0f, -1f, 0.5f)]
    [InlineData(0f, -10_000f, -1f, 0.5f)]
    [InlineData(0f, 0f, float.NaN, 0.5f)]
    [InlineData(0f, 0f, -1f, float.NegativeInfinity)]
    [InlineData(0f, 0f, 1e9f, 0.5f)]
    public void AnOrderWithAPointOffTheMapOrANumberThatIsNotOneIsInvalid(float x, float z, float spacing, float stopping)
    {
        // A Guest's order comes off the wire: the match, not the network layer, refuses what no input could give.
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _from);
        var order = MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [robot.Value], new Vector3(x, 0f, z), spacing, stopping);

        Assert.Equal(OrderRejection.InvalidOrder, TestMatches.Order(match, SideId.Cyan, order).Rejection);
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
        var playerMove = MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [robot.Value], _to, -1f, 0.5f);
        var refused = MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [enemy.Value], _to, -1f, 0.5f);
        var botMove = MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Orange, [enemy.Value], _from, -1f, 0.5f);

        match.Submit(SideId.Cyan, playerMove, new OrderTag(1));
        match.Submit(SideId.Cyan, refused, new OrderTag(2));
        TickResult result = match.Step([new ScriptedSource(MatchOrderPhase.Bots, botMove)]);

        Assert.Equal(0, result.Tick);
        Assert.Equal([new AppliedOrder(0, MatchOrderPhase.BetweenTicks, playerMove), new AppliedOrder(0, MatchOrderPhase.Bots, botMove)], result.Applied);
        Assert.Equal([1u, 2u, 0u], result.Outcomes.Select(o => o.Tag.Value));
        Assert.Equal(OrderRejection.NotOwned, result.Outcomes[1].Rejection);
        Assert.Empty(match.Step().Applied);
    }

    [Fact]
    public void AnOrderAppliesOnlyAtTheNextTickBoundary()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _from);

        match.Submit(SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [robot.Value], _to, -1f, 0.5f), new OrderTag(9));

        Assert.True(match.IsRobotIdle(robot));
        Assert.Single(match.PendingOrders);
        TickResult result = match.Step();
        Assert.Equal(new OrderTag(9), Assert.Single(result.Outcomes).Tag);
        Assert.Empty(match.PendingOrders);
        Assert.False(match.IsRobotIdle(robot));
    }

    [Fact]
    public void ARefusedOrderIsNotAppliedAndRaisesNothing()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _to);
        match.Submit(SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [enemy.Value], _from, -1f, 0.5f));
        TickResult result = match.Step();

        Assert.False(Assert.Single(result.Outcomes).Applied);
        Assert.Empty(result.Applied);
        Assert.True(match.IsRobotIdle(enemy));
    }

    [Fact]
    public void SurrenderDefeatsTheIssuer()
    {
        Match match = TestMatches.OnFlatGround();

        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.Surrender(SideId.Orange)).Succeeded);
        Assert.True(match.IsDefeated(SideId.Orange));
        Assert.True(match.Outcome.IsOver);
    }

    /// <summary>Gives its orders in one phase of the first tick it is asked in.</summary>
    private sealed class ScriptedSource(MatchOrderPhase phase, params MatchOrder[] orders) : IOrderSource
    {
        private bool _given;

        public void Produce(Match match, MatchOrderPhase asked, IOrderSink sink)
        {
            if (asked != phase || _given)
            {
                return;
            }

            _given = true;
            foreach (MatchOrder order in orders)
            {
                sink.Submit(order.Side, order);
            }
        }
    }
}
