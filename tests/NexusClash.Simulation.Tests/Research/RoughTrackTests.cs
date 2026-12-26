using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Tracks (<see cref="RoadKind.Track"/>): there at once and for nothing, slow, and gone again when nobody uses them.</summary>
public sealed class RoughTrackTests
{
    private static readonly DefinitionId _roughTracks = new("rough_tracks");
    private static readonly Vector3 _west = new(-7.5f, 0f, 14.5f);
    private static readonly Vector3 _east = new(15.5f, 0f, 14.5f);

    [Fact]
    public void ATrackLiesThereAtOnceAndGrowsOverWhenNobodyUsesItAnyMore()
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TwoDepotsOnATrack();
        EntityId line = TestCarts.Draw(match, west, east, TestCarts.Wood);
        int unused = (int)match.Mode.Roads!.Track!.LastsSeconds;

        TestResearch.Run(match, unused + 60);
        Assert.True(TestCarts.HeldAt(match, east, TestCarts.Wood) > 0, TestCarts.Describe(TestCarts.CartOf(match, cart)));
        Assert.Equal(RoadKind.Track, TestRoads.At(match, new Vector3(4.5f, 0f, 14.5f)).Kind);

        TestMatches.Order(match, SideId.Cyan, MatchOrder.ForBuilding(MatchOrderKind.RemoveLine, SideId.Cyan, line));
        TestResearch.Run(match, 60 + unused);
        Assert.Equal(0, TestRoads.LaidOf(match, RoadKind.Track));
    }

    /// <summary>What the technology opens is a kind of road, and any road that lasts takes its place.</summary>
    [Fact]
    public void ATrackHasToBeLearnedAndARoadGoesOverIt()
    {
        Match match = TestRoads.BeginAtOnce();
        Assert.Equal(OrderRejection.NeedsTechnology, TestRoads.Place(match, RoadKind.Track, _west, _east).Rejection);
        match.StageTechnologies(SideId.Cyan, [_roughTracks]);
        TestRoads.Lay(match, RoadKind.Track, _west, _east);

        TestRoads.Lay(match, RoadKind.Dirt, _west, _east);

        Assert.Equal(0, TestRoads.LaidOf(match, RoadKind.Track));
        Assert.Equal(OrderRejection.RoadIsThere, TestRoads.Place(match, RoadKind.Track, _west, _east).Rejection);
    }

    [Fact]
    public void ACartOnATrackIsStuckInAStormUntilTheGroundIsDry()
    {
        (Match match, EntityId west, EntityId east, EntityId id) = TwoDepotsOnATrack();
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        CartState cart = TestCarts.CartOf(match, id);
        Assert.True(TestMatches.RunUntil(match, () => cart is { IsOnRoad: true, Load: not null } && cart.Position.X > 0f, 60f), TestCarts.Describe(cart));

        match.StageWeather(WeatherPhase.Storm, 5);
        TestResearch.Run(match, 1);
        Vector3 stuckAt = cart.Position;
        TestResearch.Run(match, 8);
        TechnologyNoteView seen = TestTiers.SideAsSeenBy(match, SideId.Orange, SideId.Orange).Research!.Notes!.Of(match.RightsOf(SideId.Orange).Research!, TestResearch.NumberOf(match, _roughTracks));
        Assert.True(seen.SecondsWatched > 0 || seen.HeardFrom > 0); // A rival learns from watching it.
        Assert.False(match.IsStormOn);
        Assert.NotNull(match.MudNow);
        Assert.Equal((stuckAt, CartActivity.WaitsOutStorm), (cart.Position, cart.Activity));

        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, east, TestCarts.Wood) > 0, 180f), TestCarts.Describe(cart));
    }

    private static (Match Match, EntityId West, EntityId East, EntityId Cart) TwoDepotsOnATrack()
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        match.StageRoad(RoadKind.None, TestRoads.CellOf(match, _west), TestRoads.CellOf(match, _east));
        match.StageTechnologies(SideId.Cyan, [_roughTracks]);
        TestRoads.Lay(match, RoadKind.Track, _west, _east);
        return (match, west, east, cart);
    }
}
