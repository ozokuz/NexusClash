using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Reasons;

/// <summary>A Sawmill whose Wood comes on a line from another Depot says what is wrong with the line, down to the Cart or the crossing.</summary>
public sealed class LineStandstillTests
{
    [Fact]
    public void ALineWithoutCartsOrGoodsToSpareIsNamedWithWhatHelps()
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        EntityId mill = CrewedMill(match, east);
        Assert.Equal(ReasonKind.BetweenCircles, Why(match, mill)!.Cause.Kind);

        EntityId line = TestCarts.Draw(match, west, east, TestCarts.Wood);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.ForBuilding(MatchOrderKind.SetLineCarts, SideId.Cyan, line, 0));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SetKeep(SideId.Cyan, west, TestCarts.Wood, 100));
        Help(match, mill, ReasonKind.LineWithoutCarts);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Help(match, mill, ReasonKind.KeepReached);

        Assert.True(TestMatches.RunUntil(match, () => TestCarts.CartOf(match, cart).IsOnRoad, 20f));
        Assert.Equal((ReasonKind.CartComes, StandstillWeight.Passing), (Why(match, mill)!.Cause.Kind, Why(match, mill)!.Weight));

        EntityId flat = TestBatteries.Robot(match, TestCarts.CartOf(match, cart).Position.X + 5f, 14.5f);
        TestBatteries.Drain(match, flat);
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.CartOf(match, cart).Waited > 2 * TickRate.TicksPerSecond, 20f));
        Help(match, mill, ReasonKind.RobotInTheWay);
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.CartOf(match, cart).Waited == 0, 20f));

        TestCarts.CartOf(match, cart).BreakIn = 0f;
        TestMatches.RunTicks(match, 5);
        Assert.Equal(ReasonKind.CartBroken, Why(match, mill)!.Cause.Kind);
        Assert.Equal(TestCarts.CartOf(match, cart).Position, Why(match, mill)!.Cause.Place);
    }

    [Fact]
    public void AJammedCrossingIsNamedWithItsPlace()
    {
        Match match = TestCarts.Ring(carts: 72, patience: 60f);
        EntityId depot = match.Fleet!.Lines[0].To;
        EntityId mill = CrewedMill(match, depot);

        TestMatches.RunTicks(match, 60 * TickRate.TicksPerSecond);
        Assert.True(TestMatches.RunUntil(match, IsJamNamed, 60f), $"{Why(match, mill)?.Cause}");
        Vector3 place = Why(match, mill)!.Cause.Place!.Value;
        (int x, int z) = TestRoads.CellOf(match, place);
        Assert.True(match.Roads!.IsJunction(match.Roads.IndexOf(x, z)));

        // What has come so far is taken away, so only what is on the Carts can help the Sawmill.
        bool IsJamNamed()
        {
            TestMatches.SetGoods(match, SideId.Cyan, []);
            return Why(match, mill)?.Cause.Kind == ReasonKind.CrossingJammed;
        }
    }

    /// <summary>A Cart that waits a Storm out has no trouble the player could help with, however long it stands.</summary>
    [Fact]
    public void ACartInAStormIsNoTrouble()
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        EntityId mill = CrewedMill(match, east);
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.CartOf(match, cart) is { IsOnRoad: true, Load: not null }, 40f));

        match.StageWeather(WeatherPhase.Storm);
        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);

        Assert.Equal((ReasonKind.WaitsOutStorm, StandstillWeight.Passing), (Why(match, mill)!.Cause.Kind, Why(match, mill)!.Weight));
    }

    /// <summary>The Carts that somebody ordered wait for Goods without a word otherwise, and all lines with them.</summary>
    [Fact]
    public void ACartYardSaysWhatItLacksForTheCartsOrderedThere()
    {
        (Match match, EntityId west, _, _) = TestCarts.TwoDepots();
        EntityId yard = match.AddBuilding(SideId.Cyan, TestCarts.CartYard, match.GetBuilding(west).Position + new Vector3(0f, 0f, 8f));
        Assert.Null(Why(match, yard));

        TestMatches.Order(match, SideId.Cyan, MatchOrder.ForBuilding(MatchOrderKind.SetCartQueue, SideId.Cyan, yard, 1));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);

        Assert.Equal(ReasonKind.LacksGood, Why(match, yard)!.Steps[0].Kind);
    }

    private static Standstill? Why(Match match, EntityId building) => match.WhyStopped(match.GetBuilding(building));

    private static void Help(Match match, EntityId building, ReasonKind cause)
    {
        Standstill why = Why(match, building)!;
        Assert.Equal(cause, why.Cause.Kind);
        OrderOutcome given = TestMatches.Order(match, SideId.Cyan, why.Helps[0]);
        Assert.True(given.Succeeded, $"{why.Helps[0].Kind} was refused: {given.Rejection}.");
    }

    /// <summary>A Sawmill of the Clankers beside <paramref name="depot"/>, with power of its own, so only Goods can be what it lacks.</summary>
    private static EntityId CrewedMill(Match match, EntityId depot)
    {
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, match.GetBuilding(depot).Position + new Vector3(0f, 0f, 8f));
        Vector3 at = match.GetBuilding(mill).Position;
        TestPower.Add(match, TestPower.Pylon, at.X - 3.5f, at.Z + 3f);
        TestPower.AddGenerator(match, at.X, at.Z + 5f);
        EntityId[] crew = [.. Enumerable.Range(0, 2).Select(i => TestColonies.WorkerBeside(match, mill, new Vector3(3f, 0f, i)))];
        TestOrders.For(match, MatchOrderKind.Crew, crew, mill);
        Assert.True(TestMatches.RunUntil(match, () => match.WorkSpeedOf(match.GetBuilding(mill)) > 0f, 20f));
        return mill;
    }
}
