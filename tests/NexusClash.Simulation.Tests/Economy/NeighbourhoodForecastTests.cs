using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestNeighbourhood;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>What the placement preview says of good and bad neighbours, from what a LAN Guest is sent.</summary>
public sealed class NeighbourhoodForecastTests
{
    [Fact]
    public void ItNamesWhatGoesAcrossEachEdgeBothWays()
    {
        // The Metal Factory between them uses Ore, makes Metal and smokes.
        Match match = OnFlatGround();
        EntityId ore = match.AddBuilding(SideId.Cyan, TestMatches.OreStation, North, underConstruction: true);
        EntityId kitchen = match.AddBuilding(SideId.Cyan, Kitchen, West);
        EntityId rival = match.AddBuilding(SideId.Orange, TestMatches.OreStation, East);
        EntityId theirs = match.AddBuilding(SideId.Orange, Kitchen, South);

        Assert.Equal(
            [
                new NeighbourEffect(ore, NeighbourEffectKind.HelpsNew, ShippedGoods.Ore),
                new NeighbourEffect(kitchen, NeighbourEffectKind.SmokedByNew),
                new NeighbourEffect(rival, NeighbourEffectKind.CouldSellToNew, ShippedGoods.Ore),
                new NeighbourEffect(theirs, NeighbourEffectKind.SmokedByNew),
            ],
            Forecast(match, TestMatches.MetalFactory));

        // A Kitchen there would be slowed by the chimney beyond it, and a Station would feed one already smoked.
        EntityId chimney = match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, West + new Vector3(0f, 0f, 3f));
        Assert.DoesNotContain(new NeighbourEffect(kitchen, NeighbourEffectKind.SmokedByNew), Forecast(match, TestMatches.MetalFactory));
        Assert.DoesNotContain(Forecast(match, Kitchen), effect => effect.Building == chimney);
        Assert.Contains(new NeighbourEffect(kitchen, NeighbourEffectKind.HelpedByNew, ShippedGoods.Wood), Forecast(match, TestMatches.Station));
    }

    [Fact]
    public void TheFinishedBuildingGetsWhatThePreviewSaid()
    {
        Match match = OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestMatches.Station, West);
        match.AddBuilding(SideId.Cyan, TestMatches.Station, North);
        match.AddBuilding(SideId.Cyan, TestMatches.OreStation, East);
        match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, South);
        ValueList<NeighbourEffect> forecast = Forecast(match, Kitchen);

        EntityId built = match.AddBuilding(SideId.Cyan, Kitchen, Middle);

        NeighbourhoodView actual = Seen(match).Buildings.Single(building => building.Id == built).Detail!.Neighbourhood!;
        Assert.Equal(2, actual.GoodNeighbours.Count);
        Assert.Equal(
            actual.GoodNeighbours.Select(neighbour => (neighbour.Building, (DefinitionId?)neighbour.Good)),
            forecast.Where(effect => effect.Kind == NeighbourEffectKind.HelpsNew).Select(effect => (effect.Building, effect.Good)));
        Assert.True(actual.IsSmoked);
        Assert.Single(forecast, effect => effect.Kind == NeighbourEffectKind.SmokesNew);
        Assert.Equal(5, actual.BatchesToFree);
    }

    [Fact]
    public void EveryoneWhoSeesItSeesThatABuildingIsMadeBigger()
    {
        Match match = OnFlatGround();
        EntityId kitchen = match.AddBuilding(SideId.Orange, Kitchen, Middle);
        TestOrders.OnBuilding(match, MatchOrderKind.MakeBigger, kitchen);
        TestMatches.RunTicks(match, CycleTicks - 1);

        Assert.Equal(BiggerSeconds - 1, Seen(match).Buildings.Single().Upgrade!.SecondsLeft, 0.01f);
        TestMatches.RunTicks(match, BiggerSeconds * CycleTicks);
        Assert.False(Seen(match).Buildings.Single().Upgrade!.IsClosed);
    }

    private static MatchView Seen(Match match) =>
        MatchSnapshot.Decode(MatchSnapshot.Encode(Observer.Observe(match, Viewer.Of(SideId.Cyan)), [])).View;

    private static ValueList<NeighbourEffect> Forecast(Match match, DefinitionId building) => NeighbourhoodForecast.Of(
        Seen(match), match.Definitions, match.Settings, SideId.Cyan, building, Middle, BuildRotation.Deg0);
}
