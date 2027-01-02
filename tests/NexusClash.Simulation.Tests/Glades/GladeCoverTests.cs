using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>The Cover of a Glade: nobody walks or sees through it until somebody opens it, and then everybody can.</summary>
public sealed class GladeCoverTests
{
    private static readonly DefinitionId _tools = new("tools");

    [Fact]
    public void ACutLaneOpensTheWayAndTheSight()
    {
        Match match = TestGlades.Begin(fogOfWar: true);
        EntityId[] workers = TestGlades.Workers(match, SideId.Cyan, 2);
        Vector3 inside = TestGlades.Middle + new Vector3(-3f, 0f, 0f);
        TestMatches.RunTicks(match, 5);
        Assert.False(match.Pathfinder.FindPath(TestGlades.Edge(SideId.Cyan), inside).IsComplete);
        Assert.Equal(VisibilityState.Unexplored, match.Fog.CellAt(SideId.Cyan, inside));

        TestGlades.CutIn(match, SideId.Cyan, workers);
        TestMatches.RunTicks(match, 30);

        Assert.True(match.Pathfinder.FindPath(TestGlades.Edge(SideId.Cyan), inside).IsComplete);
        Assert.DoesNotContain(match.Pathfinder.FindPath(TestGlades.Edge(SideId.Cyan), inside).Corners, corner => corner.X > TestGlades.Middle.X);
        Assert.Equal(VisibilityState.Visible, match.Fog.CellAt(SideId.Cyan, inside));
        Assert.True(match.Piles.Where(pile => pile.Good == ShippedGoods.Wood).Sum(pile => pile.Amount) > 0);
        Assert.Null(match.FindGoodsError());

        // Orange hasn't seen the lane.
        Assert.Equal((true, false), (TestGlades.Seen(match, SideId.Cyan).IsOpen, TestGlades.Seen(match, SideId.Orange).IsOpen));
        Assert.Empty(TestGlades.Seen(match, SideId.Orange).Gone);
    }

    /// <summary>A Storm freezes Blue ice shut again, but not where it was melted with Coal, and nobody hears that being done.</summary>
    [Theory]
    [InlineData("pick", false)]
    [InlineData("melt", true)]
    public void AStormClosesACoverThatIsNotHeldOpen(string opening, bool staysOpen)
    {
        Match match = TestGlades.Begin(cover: new DefinitionId("blue_ice"), world: new DefinitionId("long_frost"));
        match.StageWeather(WeatherPhase.Calm, secondsLeft: 3600f);
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(new("coal"), 10)]);
        EntityId[] workers = TestGlades.Workers(match, SideId.Cyan, 2);
        Assert.Equal(OrderRejection.None, TestGlades.Open(match, SideId.Cyan, workers, new DefinitionId(opening)));
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match) is { IsOpen: true, Lanes.Count: 0 }, 300f), "The lane was never done.");
        TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, workers, new Vector3(-20f, 0f, 0f), 1f, 0.5f));
        TestLongEvents.Run(match, 15f);
        Vector3 inside = TestGlades.Middle + new Vector3(-3f, 0f, 0f);
        Assert.True(match.Pathfinder.FindPath(TestGlades.Edge(SideId.Cyan), inside).IsComplete);

        match.StageWeather(WeatherPhase.Omen, secondsLeft: 1f);
        TestLongEvents.Run(match, 5f);
        Assert.Equal(staysOpen, match.Pathfinder.FindPath(TestGlades.Edge(SideId.Cyan), inside).IsComplete);
    }

    /// <summary>The whole Cover burns, and what is inside is worth half.</summary>
    [Fact]
    public void AFireOpensAllOfItAndSpoilsWhatIsInside()
    {
        Match match = TestGlades.Begin();
        EntityId[] workers = TestGlades.Workers(match, SideId.Cyan, 1);
        Assert.Equal(OrderRejection.None, TestGlades.Open(match, SideId.Cyan, workers, new DefinitionId("burn")));
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).Lanes.Count == 0, 90f));
        GladeView glade = TestGlades.Seen(match);
        Assert.DoesNotContain(Enumerable.Range(0, glade.Cells * glade.Cells), cell => glade.Screen()[cell]);
        Assert.InRange(glade.Content!.KeepsPerMille, 1, 999);
    }

    /// <summary>The Ammo is brought first and used up, the lane is open at once, and Orange hears it.</summary>
    [Fact]
    public void ABlastCostsGoodsAndIsHeardByAll()
    {
        Match match = TestGlades.Begin(fogOfWar: true, cover: TestGlades.Rockfall, faction: new DefinitionId("clankers"));
        EntityId[] workers = TestGlades.Workers(match, SideId.Cyan, 1);
        DefinitionId blast = new("blast");
        TestColonies.Empty(match, TestColonies.HqOf(match), ShippedGoods.Ammo);
        Assert.Equal(OrderRejection.NotEnoughGoods, TestGlades.Open(match, SideId.Cyan, workers, blast));
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(ShippedGoods.Ammo, 10)]);
        Assert.Equal(OrderRejection.None, TestGlades.Open(match, SideId.Cyan, workers, blast));
        System.Collections.Generic.List<TickEvent> heard = [];
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).IsOpen, 60f, heard));
        Assert.Contains(Observer.FilterEvents(heard, null, match, Viewer.Of(SideId.Orange)), each => each is GladeBlasted);
        Assert.Equal(0, TestColonies.In(match, TestColonies.HqOf(match), StoreRole.Depot)[ShippedGoods.Ammo]);
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>Whoever lives beside a Perilous Glade has time to come and see: no crew, fire, blast or gate lets anybody through sooner.</summary>
    [Theory]
    [InlineData("thicket", "fell")]
    [InlineData("thicket", "burn")]
    [InlineData("rockfall", "blast")]
    [InlineData("old_wall", "gate")]
    public void NoWayIntoAPerilousGladeIsQuick(string cover, string opening)
    {
        Match match = TestGlades.BeginWith(new DefinitionId("weaver"), cover: new DefinitionId(cover), faction: new DefinitionId("clankers"));
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(ShippedGoods.Ammo, 10), new GoodAmount(_tools, 1)]);
        Assert.Equal(OrderRejection.None, TestGlades.Open(match, SideId.Cyan, TestGlades.Workers(match, SideId.Cyan, 4), new DefinitionId(opening)));
        Assert.False(TestMatches.RunUntil(match, () => TestGlades.Seen(match).IsOpen, 119f));
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).IsOpen, 60f));
    }

    /// <summary>The bell calls it into the Shelter in the middle of a cell, and after the all-clear it cuts the same lane to its end.</summary>
    [Fact]
    public void AWorkerThatIsCalledAwayGoesOnWithItsLaneAfterwards()
    {
        Match match = TestGlades.Begin();
        EntityId shelter = TestWeather.AddShelter(match, TestGlades.Edge(SideId.Cyan) + new Vector3(-6f, 0f, 0f));
        EntityId[] workers = TestGlades.Workers(match, SideId.Cyan, 1);
        Assert.Equal(OrderRejection.None, TestGlades.Open(match, SideId.Cyan, workers));
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).Lanes[0].Done == 1, 40f));
        match.StageWeather(WeatherPhase.Omen, secondsLeft: 60);
        Assert.True(TestWeather.Ring(match).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, shelter, workers), 20f));
        Assert.True(TestWeather.AllClear(match).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).IsOpen, 60f));
    }

    /// <summary>People cross it as if nothing was there, which opens the Glade; it still hides what is inside, and no road can lie on it.</summary>
    [Fact]
    public void PeopleWalkOverASaltCrustWhereNoRoadGoes()
    {
        Match match = TestColonies.Begin(fogOfWar: true, world: TestColonies.MineralPlanet);
        match.AddGlade(TestGlades.Middle, new DefinitionId("star_floor"), new DefinitionId("salt_crust"));
        EntityId[] workers = TestGlades.Workers(match, SideId.Cyan, 1);
        TestMatches.RunTicks(match, 30);
        Assert.False(TestGlades.Seen(match).IsOpen);
        Assert.Equal(VisibilityState.Unexplored, match.Fog.CellAt(SideId.Cyan, TestGlades.Middle));
        Assert.NotEqual(OrderRejection.None, TestRoads.Place(match, RoadKind.Dirt, TestGlades.Middle + new Vector3(-6.5f, 0f, -3f), TestGlades.Middle + new Vector3(-6.5f, 0f, 3f)).Rejection);

        TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, workers, TestGlades.Middle + new Vector3(-3f, 0f, 0f), 1f, 0.5f));
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).IsOpen, 20f));
        TestMatches.RunTicks(match, 30);
        Assert.Empty(TestGlades.Seen(match).Gone);
        Assert.Equal((true, false), (TestGlades.Seen(match, SideId.Cyan).IsOpen, TestGlades.Seen(match, SideId.Orange).IsOpen));
        Assert.NotNull(TestGlades.Seen(match, SideId.Cyan).Content);
    }

    /// <summary>Cyan opens it with Tools, and Orange walks through and shuts it. Cyan believes it open until it looks, and a Worker of its that is still inside gets out for nothing.</summary>
    [Fact]
    public void AnybodyShutsTheGateOfAnOldWall()
    {
        Match match = TestGlades.Begin(fogOfWar: true, cover: new DefinitionId("old_wall"), ring: 3); // As thick as in Long Combined.
        DefinitionId gate = new("gate");
        EntityId[] cyan = TestGlades.Workers(match, SideId.Cyan, 1);
        EntityId inside = TestGlades.Workers(match, SideId.Cyan, 1)[0];
        TestColonies.Empty(match, TestColonies.HqOf(match), _tools);
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(_tools, 1)]);
        Assert.Equal(OrderRejection.GateIsShut, Shut(match, SideId.Cyan, cyan));
        Assert.Equal(OrderRejection.None, TestGlades.Open(match, SideId.Cyan, cyan, gate));
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).Gate == GladeGate.Open, 60f));
        Assert.Equal(OrderRejection.None, Shut(match, SideId.Cyan, cyan));
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).Gate == GladeGate.Shut, 10f), $"{match.Units.First(unit => unit.Id == cyan[0]).Position}");
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(_tools, 1)]);
        Assert.Equal(OrderRejection.None, TestGlades.Open(match, SideId.Cyan, cyan, gate));
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).Gate == GladeGate.Open, 60f));
        Send(match, inside, TestGlades.Middle + new Vector3(2f, 0f, 0f));
        Send(match, cyan[0], new Vector3(-28f, 0f, 0f));
        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);

        EntityId[] orange = [match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), TestGlades.Edge(SideId.Cyan))];
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        Assert.Equal(OrderRejection.None, Shut(match, SideId.Orange, orange));
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).Gate == GladeGate.Shut, 30f));
        Assert.False(match.Pathfinder.FindPath(TestGlades.Edge(SideId.Cyan), TestGlades.Middle).IsComplete);
        Assert.Equal((true, GladeGate.Shut), (TestGlades.Seen(match, SideId.Orange).IsOpen, TestGlades.Seen(match, SideId.Orange).Gate));
        Assert.Equal(GladeGate.Open, TestGlades.Seen(match, SideId.Cyan).Gate);

        // Somebody outside begins at the gate and is called off before the Tool is there. The one inside needs neither.
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(_tools, 1)]);
        Assert.Equal(OrderRejection.None, TestGlades.Open(match, SideId.Cyan, cyan, gate));
        Send(match, cyan[0], new Vector3(-28f, 0f, 0f));
        TestColonies.Empty(match, TestColonies.HqOf(match), _tools);
        Assert.Equal(OrderRejection.None, TestGlades.Open(match, SideId.Cyan, [inside], gate));
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).Gate == GladeGate.Open, 30f));
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>Taking the wall down where the gate is leaves nothing to shut.</summary>
    [Fact]
    public void AGateThatWasTakenDownStaysOpen()
    {
        Match match = TestGlades.Begin(cover: new DefinitionId("old_wall"));
        EntityId[] workers = TestGlades.Workers(match, SideId.Cyan, 3);
        Assert.Equal(OrderRejection.None, TestGlades.Open(match, SideId.Cyan, workers));
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).IsOpen, 90f));
        Assert.Equal(GladeGate.Broken, TestGlades.Seen(match).Gate);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Equal(OrderRejection.NoGateThere, Shut(match, SideId.Orange, TestGlades.Workers(match, SideId.Orange, 1)));
    }

    /// <summary>Cyan opened the gate and went away. That a rival broke it is news that Cyan has to go and see.</summary>
    [Fact]
    public void NobodyIsToldOfABrokenGateBeforeTheySeeIt()
    {
        Match match = TestGlades.Begin(fogOfWar: true, cover: new DefinitionId("old_wall"));
        EntityId[] cyan = TestGlades.Workers(match, SideId.Cyan, 1);
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(_tools, 1)]);
        Assert.Equal(OrderRejection.None, TestGlades.Open(match, SideId.Cyan, cyan, new DefinitionId("gate")));
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).Gate == GladeGate.Open, 60f));
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        Send(match, cyan[0], new Vector3(-28f, 0f, 0f));
        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);
        match.Glades[0].IsGateBroken = true;
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        Assert.Equal((GladeGate.Broken, GladeGate.Open), (TestGlades.Seen(match).Gate, TestGlades.Seen(match, SideId.Cyan).Gate));

        Send(match, cyan[0], TestGlades.Edge(SideId.Cyan));
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match, SideId.Cyan).Gate == GladeGate.Broken, 30f));
        Assert.Equal(OrderRejection.NoGateThere, Shut(match, SideId.Cyan, cyan));
    }

    private static OrderRejection Shut(Match match, SideId side, EntityId[] workers) =>
        TestMatches.Order(match, side, MatchOrder.ShutGladeGate(side, workers, TestGlades.Seen(match).Id)).Rejection;

    private static void Send(Match match, EntityId unit, Vector3 to) =>
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [unit], to, 1f, 0.5f)).Succeeded);
}
