using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Gates;

/// <summary>Who gets through a Road Gate, and what Carts make of it. The gates stand in a wall across the whole Map, so there is no way round.</summary>
public sealed class RoadGateTests
{
    private static readonly Vector3 _gate = new(0.5f, 0f, 0.5f);

    [Fact]
    public void ItStopsEnemiesAndNobodyElseWhileSomebodyIsInIt()
    {
        (Match match, EntityId gate) = Walled();
        TestWatches.Man(match, gate);
        TestMatches.RunTicks(match, 2);
        Assert.True(PostOf(match, SideId.Orange, gate).IsShut);
        Assert.False(GetsThrough(match, SideId.Orange));
        Assert.True(GetsThrough(match, SideId.Cyan));
        Assert.True(GetsThrough(match, SideId.Neutral));

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.HoldGate(SideId.Cyan, gate, open: true)).Succeeded);
        TestMatches.RunTicks(match, 2);
        Assert.False(PostOf(match, SideId.Orange, gate).IsShut);
        Assert.True(GetsThrough(match, SideId.Orange));

        TestMatches.Order(match, SideId.Cyan, MatchOrder.HoldGate(SideId.Cyan, gate, open: false));
        TestMatches.RunTicks(match, 2);
        Assert.False(GetsThrough(match, SideId.Orange));
        TestOrders.OnBuilding(match, MatchOrderKind.ReleaseCrew, gate); // Nobody stays to mind the beam.
        TestMatches.RunTicks(match, 2);
        Assert.True(GetsThrough(match, SideId.Orange));
    }

    /// <summary>One told to go past it waits there and goes on when it opens.</summary>
    [Fact]
    public void WhoeverHasToGoPastItWaitsUntilItOpens()
    {
        (Match match, EntityId gate) = Walled();
        TestWatches.Man(match, gate);
        TestMatches.RunTicks(match, 2);
        EntityId traveller = match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), new Vector3(9f, 0f, 4f));
        Assert.True(TestOrders.Move(match, SideId.Orange, [traveller], new Vector3(-9f, 0f, 9f)).Succeeded);
        TestMatches.RunTicks(match, 15 * TickRate.TicksPerSecond);
        Assert.InRange(match.GetUnit(traveller).Position.X, 0.5f, 4f);

        TestMatches.Order(match, SideId.Cyan, MatchOrder.HoldGate(SideId.Cyan, gate, open: true));
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(traveller).Position.X < -6f, 30f));
    }

    /// <summary>The path was found while the gate was open. It shuts before the enemy is there, but never on one that stands in it.</summary>
    [Fact]
    public void ItShutsInFrontOfAnEnemyButNotOnOne()
    {
        (Match match, EntityId gate) = Walled();
        TestWatches.Man(match, gate);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.HoldGate(SideId.Cyan, gate, open: true));
        EntityId inside = match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), _gate);
        EntityId coming = match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), _gate + new Vector3(6f, 0f, 0f));
        TestOrders.Move(match, SideId.Orange, [coming], new Vector3(-9f, 0f, 9f));
        TestMatches.RunTicks(match, 5);

        TestMatches.Order(match, SideId.Cyan, MatchOrder.HoldGate(SideId.Cyan, gate, open: false));
        TestMatches.RunTicks(match, 5);
        Assert.False(PostOf(match, SideId.Cyan, gate).IsShut);

        TestMatches.Order(match, SideId.Orange, MatchOrder.DebugDestroy(SideId.Orange, inside));
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
        Assert.True(PostOf(match, SideId.Cyan, gate).IsShut);
        Assert.True(match.GetUnit(coming).Position.X > 0.5f, "It walked through a shut gate.");
    }

    /// <summary>Fighters that are told to fight their way through break it.</summary>
    [Fact]
    public void FightersOnTheirWayBreakIt()
    {
        (Match match, EntityId gate) = Walled();
        TestWatches.Man(match, gate);
        EntityId[] fighters = [.. Enumerable.Range(0, 6).Select(i => TestWatches.Enemy(match, new Vector3(9f, 0f, i - 3f)))];
        Assert.True(TestOrders.Move(match, SideId.Orange, fighters, new Vector3(-14f, 0f, 0f), MatchOrderKind.AttackMove).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(gate, out _), 120f), "They stand before it.");
    }

    /// <summary>A line of Carts through a gate of its own Side goes on, only slower.</summary>
    [Fact]
    public void ItsOwnCartsWaitForTheBeamAndGoOn()
    {
        float open = SecondsFor(shut: false);
        float shut = SecondsFor(shut: true);
        Assert.InRange(shut - open, 1f, 8f);

        static float SecondsFor(bool shut)
        {
            (Match match, EntityId gate, EntityId east, _) = GateOnLine(SideId.Cyan);
            TestMatches.Order(match, SideId.Cyan, MatchOrder.HoldGate(SideId.Cyan, gate, open: !shut)); // Robots need nobody in it.

            long from = match.Tick;
            Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, east, TestCarts.Wood) > 0, 120f), "The Carts stand still.");
            return TickRate.SecondsOf((int)(match.Tick - from));
        }
    }

    /// <summary>A Cart whose only road leads through an enemy's gate gets off it, and goes on when the gate is open again. A match that goes on from a Keyframe does the same.</summary>
    [Fact]
    public void AnEnemysCartWaitsBesideTheRoadUntilTheGateIsOpenOrBroken()
    {
        (Match match, EntityId gate, EntityId east, EntityId cart) = GateOnLine(SideId.Orange);
        EntityId guard = match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), match.GetBuilding(gate).Position + new Vector3(0f, 0f, 2.5f));
        TestOrders.Submit(match, MatchOrderKind.Crew, SideId.Orange, [guard], gate);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(gate).Post.Keeper > 0, 15f));
        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);
        Assert.Equal(0, TestCarts.HeldAt(match, east, TestCarts.Wood));
        Assert.Equal(CartActivity.NoRoad, TestCarts.CartOf(match, cart).Activity);
        TestKeyframes.AssertPlaysOn(match, () => GateOnLine(SideId.Orange).Match, played => TestMatches.RunTicks(played, 200));

        TestMatches.Order(match, SideId.Orange, MatchOrder.HoldGate(SideId.Orange, gate, open: true));
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, east, TestCarts.Wood) > 0, 90f), TestCarts.Describe(TestCarts.CartOf(match, cart)));
    }

    /// <summary>One of Orange has a place in a Shelter behind the wall, and nobody else of Orange gets in with it.</summary>
    [Fact]
    public void AGuestWithAPlaceInAShelterBehindItGetsThrough()
    {
        (Match match, EntityId gate) = Walled();
        TestWatches.Man(match, gate);
        match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(24f, 0f, -16f));
        EntityId shelter = match.AddBuilding(SideId.Cyan, TestWeather.Shelter, new Vector3(-8f, 0f, 8f));
        EntityId guest = match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), new Vector3(5f, 0f, 4f));
        match.StageWeather(WeatherPhase.Omen);
        OrderOutcome made = TestMatches.Order(match, SideId.Orange, MatchOrder.MakeOffer(SideId.Orange, new OfferTerms(SideId.Cyan, [], [OfferItem.Places(1)])));
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.AnswerOffer(SideId.Cyan, made.Created, isYes: true)).Succeeded);

        TestMatches.Order(match, SideId.Orange, MatchOrder.Bell(SideId.Orange, rings: true));
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, shelter, [guest]), 30f));
        Assert.True(PostOf(match, SideId.Cyan, gate).IsShut);
        Assert.False(GetsThrough(match, SideId.Orange));
    }

    /// <summary>A Cart keeps the cells it has passed on its route until it arrives. That doesn't hold the gate behind it open.</summary>
    [Fact]
    public void ItShutsBehindAnEnemysCartThatIsThrough()
    {
        (Match match, EntityId gate, EntityId east, EntityId cart) = GateOnLine(SideId.Orange);
        EntityId guard = match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), match.GetBuilding(gate).Position + new Vector3(0f, 0f, 2.5f));
        TestMatches.Order(match, SideId.Orange, MatchOrder.HoldGate(SideId.Orange, gate, open: true));
        TestOrders.Submit(match, MatchOrderKind.Crew, SideId.Orange, [guard], gate);
        float beyond = match.GetBuilding(gate).Position.X + 2.5f;
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.CartOf(match, cart) is { IsOnRoad: true, Load: not null } driving && driving.Position.X > beyond, 120f));

        TestMatches.Order(match, SideId.Orange, MatchOrder.HoldGate(SideId.Orange, gate, open: false));
        TestMatches.RunTicks(match, 3);
        Assert.True(match.GetBuilding(gate).Post.Keeper > 0);
        Assert.True(TestCarts.CartOf(match, cart).IsOnRoad);
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, east, TestCarts.Wood) > 0, 60f), "It turned round.");
    }

    /// <summary>The beam of a broken gate cuts the road until somebody lays that piece again. Everybody can walk there.</summary>
    [Fact]
    public void ABrokenGateCutsItsRoadUntilThatIsCleared()
    {
        (Match match, EntityId gate, _, _) = GateOnLine(SideId.Cyan);
        Vector3 place = match.GetBuilding(gate).Position;
        Assert.Equal(RoadKind.Dirt, TestRoads.At(match, place).Kind);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, gate));
        TestMatches.RunTicks(match, 2);

        Assert.Equal(RoadKind.None, TestRoads.At(match, place).Kind);
        PacketWriter writer = new();
        MatchViewCodec.Write(writer, Observer.Observe(match, Viewer.Of(SideId.Orange)));
        BrokenBeamView beam = Assert.Single(MatchViewCodec.Read(new PacketReader(writer.ToArray())).BrokenBeams);
        Assert.True(Vector3.Distance(place, beam.Position) < 0.1f);

        TestRoads.Lay(match, RoadKind.Dirt, place, place);
        TestMatches.RunTicks(match, 2);
        Assert.Empty(Observer.Observe(match, Viewer.Of(SideId.Orange)).BrokenBeams);
    }

    /// <summary>Where Workers lay roads that piece is planned already, for nothing, and one of them who is sent there lays it.</summary>
    [Fact]
    public void OwnWorkersLayTheRoadUnderABrokenGateAgain()
    {
        Match match = TestColonies.Begin();
        EntityId gate = match.AddBuilding(SideId.Cyan, TestWatches.RoadGate, _gate, BuildRotation.Deg90);
        (int x, int z) = TestRoads.CellOf(match, _gate);
        match.Roads!.Set(match.Roads.IndexOf(x, z), RoadCell.Of(RoadKind.Dirt));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, gate));
        TestMatches.RunTicks(match, 2);
        Assert.Equal(RoadKind.None, TestRoads.At(match, _gate).Kind);

        EntityId worker = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _gate + new Vector3(0f, 0f, 3f));
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.WorkOnRoads(SideId.Cyan, [worker], (x, z))).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => TestRoads.At(match, _gate).Kind == RoadKind.Dirt, 60f), "Nobody laid it again.");
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>A wall of Depots from north to south with a gate in it that opens from west to east.</summary>
    private static (Match Match, EntityId Gate) Walled()
    {
        Match match = TestColonies.Begin();
        EntityId gate = match.AddBuilding(SideId.Cyan, TestWatches.RoadGate, _gate, BuildRotation.Deg90);
        foreach (int side in new[] { -1, 1 })
        {
            float size = match.Definitions.GetBuilding(TestColonies.Depot).DepthCells;
            for (float z = 1.5f; z < 32f; z += size)
            {
                match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(0.5f, 0f, 0.5f + (side * (z + (size / 2f)))));
            }
        }

        return (match, gate);
    }

    /// <summary>Two Depots with a road between them and a line, and a gate of <paramref name="keeper"/> over the middle of it.</summary>
    private static (Match Match, EntityId Gate, EntityId East, EntityId Cart) GateOnLine(SideId keeper)
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        EntityId gate = match.AddBuilding(keeper, TestWatches.RoadGate, new Vector3(5.5f, 0f, 14.5f), BuildRotation.Deg90);
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        return (match, gate, east, cart);
    }

    private static bool GetsThrough(Match match, SideId side) =>
        match.Pathfinder.FindPath(new Vector3(8f, 0f, 8f), new Vector3(-8f, 0f, 8f), match.ClosedTo(side)).IsComplete;

    private static PostView PostOf(Match match, SideId viewer, EntityId building) =>
        Observer.Observe(match, Viewer.Of(viewer)).Buildings.Single(each => each.Id == building).Post!;
}
