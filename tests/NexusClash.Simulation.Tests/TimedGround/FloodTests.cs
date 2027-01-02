using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.TimedGround;

/// <summary>Timed ground in a colony (ADR 0053): what a Storm that floods it does to the clock and to stilts, and how Carts wait.</summary>
public sealed class FloodTests
{
    /// <summary>The Omen opens ground that the tide never does, and the Storm after it closes more than stilts stand. Everybody sees all that coming on one clock. Once it is over, the tide goes on.</summary>
    [Fact]
    public void AFloodOpensTheDeepFirstAndThenStopsEvenWhatStandsOnStilts()
    {
        Match match = TestTides.BeginColony();
        EntityId raised = TestCarts.AddDepot(match, new Vector3(-4f, 0f, 8f), TestCarts.Wood, 50);
        TestMatches.RunTicks(match, 1);
        OrderOutcome stilts = TestMatches.Order(match, SideId.Cyan, MatchOrder.PutOnStilts(SideId.Cyan, raised));
        Assert.True(stilts.Succeeded, stilts.Rejection.ToString());
        match.StageTimedGround(TestTides.In, secondsLeft: 40f);
        TestMatches.RunTicks(match, 1);
        Assert.True(match.GetBuilding(raised).IsOperational);

        match.StageWeather(WeatherPhase.Omen, secondsLeft: 3f);
        TestMatches.RunTicks(match, 1);

        Assert.Equal(0, match.ClosedGround);
        GroundView seen = Sent(match).Ground!;
        Assert.Equal((true, TestTides.LowMask | TestTides.DeepMask), (seen.Ahead[0].IsStorm, seen.Ahead[0].Closed));
        Assert.InRange(seen.SecondsToClosing!.Value, 2f, 3f);

        TestMatches.RunTicks(match, 4 * TickRate.TicksPerSecond);
        Assert.Equal(WeatherPhase.Storm, match.Weather!.Phase);
        Assert.False(match.GetBuilding(raised).IsOperational);

        match.StageWeather(WeatherPhase.Storm, secondsLeft: 1f);
        match.StageTimedGround(TestTides.Out, secondsLeft: 60f);
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        Assert.Equal(TestTides.DeepMask, match.ClosedGround);
        Assert.True(match.GetBuilding(raised).IsOperational);
    }

    /// <summary>A Cart that the tide reaches on its road stands there with its load and its puller, and both go on unharmed once the ground is open.</summary>
    [Fact]
    public void ACartWaitsUnderWaterAndLosesNothing()
    {
        Match match = TestTides.BeginColony();
        EntityId west = TestCarts.AddDepot(match, new Vector3(-14f, 0f, 14f), TestCarts.Wood, 0);
        EntityId east = TestCarts.AddDepot(match, new Vector3(18f, 0f, 14f), TestCarts.Wood, 0);
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, [new(TestColonies.Stone, 200)]);
        match.StageTimedGround(TestTides.Out, secondsLeft: 90f);
        TestMatches.RunTicks(match, 1);
        TestRoads.Lay(match, RoadKind.Dirt, new Vector3(-11.5f, 0f, 14.5f), new Vector3(15.5f, 0f, 14.5f));
        match.StageGoods(west, StoreRole.Depot, [new GoodAmount(TestCarts.Wood, 100)]);
        CartState cart = TestCarts.CartOf(match, match.AddCart(SideId.Cyan, west));
        TestColonies.WorkerBeside(match, west, new Vector3(0f, 0f, 3f));
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        Assert.True(TestMatches.RunUntil(match, () => cart.Load != null && cart.Position.X > -3f, 80f), TestCarts.Describe(cart));
        (EntityId puller, int load, int hp) = (cart.Puller, cart.Amount, match.GetUnit(cart.Puller).Hp);

        match.StageTimedGround(TestTides.In, secondsLeft: 10f);
        TestMatches.RunTicks(match, 1);
        Vector3 stood = cart.Position;
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);

        Assert.Equal((CartActivity.WaitsForGround, stood, load, puller), (cart.Activity, cart.Position, cart.Amount, cart.Puller));
        Assert.Equal(hp, match.GetUnit(puller).Hp);
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, east, TestCarts.Wood) == load, 60f), TestCarts.Describe(cart));
    }

    private static MatchView Sent(Match match)
    {
        PacketWriter writer = new();
        MatchViewCodec.Write(writer, Observer.Observe(match, Viewer.Of(SideId.Cyan)));
        return MatchViewCodec.Read(new PacketReader(writer.ToArray()));
    }
}
