using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>The Cover of a Glade: nobody walks or sees through it until somebody opens it, and then everybody can.</summary>
public sealed class GladeCoverTests
{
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

    /// <summary>Whoever lives beside a Perilous Glade has time to come and see: no crew, fire or blast is through sooner.</summary>
    [Theory]
    [InlineData("thicket", "fell")]
    [InlineData("thicket", "burn")]
    [InlineData("rockfall", "blast")]
    public void NoWayIntoAPerilousGladeIsQuick(string cover, string opening)
    {
        Match match = TestGlades.BeginWith(new DefinitionId("weaver"), cover: new DefinitionId(cover), faction: new DefinitionId("clankers"));
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(ShippedGoods.Ammo, 10)]);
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
}
