using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Runaway Pack Train's kind of contest: a beast follows whoever fed it, until it is hungry or somebody has better food.</summary>
public sealed class PackTrainTests
{
    private const int MealSeconds = 6;
    private const int Meal = 2;
    private const int Load = 8;

    /// <summary>Beasts prefer Ore to Wood here. They carry Ore, which costs 12.</summary>
    private static readonly MapEventsRecord _events = TestMapEvents.With(new MapEventRecord
    {
        Id = new("test_pack_train"),
        RumourSeconds = TestMapEvents.Rumour,
        StaySeconds = 120,
        Places = [PlaceSharing.Everyone],
        Contest = new LeadBeasts(TestMatches.Worker, Count: 2, SpreadRadius: 1f, [ShippedGoods.Ore, ShippedGoods.Wood], Meal, MealSeconds, Load, LeastPrice: 12, MostPrice: 12, HomeReach: 7f, HerdRadius: 3f, PauseSeconds: 4f),
    });

    [Fact]
    public void AFedBeastBringsItsLoadHome()
    {
        Match match = Open();
        Vector3 home = match.Buildings.First(building => building.Side == SideId.Orange).Position;
        EntityId worker = match.SpawnUnit(SideId.Orange, TestMatches.Worker, home * 0.5f);
        Assert.Equal(OrderRejection.None, Send(match, SideId.Orange, worker, beast: 1, food: 1));
        TestKeyframes.AssertPlaysOn(match, Create, each => TestMatches.RunUntil(each, () => Seen(each, SideId.Orange).Beasts[1].IsHome, 60));

        BeastView beast = Seen(match, SideId.Orange).Beasts[1];
        Assert.True(beast is { IsHome: true, Side: SideId.Orange, Unit.IsNone: true });
        Assert.Null(Seen(match, SideId.Cyan).Beasts[1].Load);
        Assert.Equal(40 + Load, match.Goods.Available(SideId.Orange, GoodsContext.SideWide, ShippedGoods.Ore));
        Assert.True(match.Goods.Available(SideId.Orange, GoodsContext.SideWide, ShippedGoods.Wood) < 40);
        UnitState other = Assert.Single(match.Units, unit => unit.Side == SideId.Neutral);
        Assert.Equal(TestMatches.Worker, other.Definition);

        // One that dies is nobody's, and with none left it is over.
        other.TakeDamage(other.Hp);
        TestMatches.RunTicks(match, 2);
        Assert.Equal([(SideId.Orange, 1)], match.LastEvent!.Sides.Select(share => (share.Side, share.Score)));
    }

    /// <summary>What Orange fed Wood turns round for Cyan's Ore, and not for Cyan's Wood.</summary>
    [Fact]
    public void OnlyBetterFoodCallsItAway()
    {
        Match match = Open();
        EntityId orange = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(0f, 0f, 2f));
        EntityId cyan = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(9f, 0f, -1f));
        Send(match, SideId.Orange, orange, beast: 0, food: 1);
        Assert.True(TestMatches.RunUntil(match, () => Seen(match, null).Beasts[0].Side == SideId.Orange, 10));
        Send(match, SideId.Cyan, cyan, beast: 0, food: 1);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Equal(SideId.Orange, Seen(match, null).Beasts[0].Side);

        Send(match, SideId.Cyan, cyan, beast: 0, food: 0);
        Assert.True(TestMatches.RunUntil(match, () => Seen(match, null).Beasts[0].Side == SideId.Cyan, 5));
        Assert.Equal(40 - Meal, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Ore));
    }

    /// <summary>The HQs are as wide as those of the game: nobody can walk to the middle of one.</summary>
    private static Match Create() => TestMapEvents.OnFlatGround(_events, with: from => from.With(buildings: [.. from.Buildings.Select(building => building.Id == TestMatches.Hq ? building with { WidthCells = 8, DepthCells = 8 } : building)]));

    /// <summary>Both have an HQ far from the beasts.</summary>
    private static Match Open()
    {
        Match match = Create();
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-22f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(22f, 0f, 0f));
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        return match;
    }

    private static OrderRejection Send(Match match, SideId side, EntityId worker, int beast, int food) => TestMatches.Order(
        match, side, MatchOrder.AttendEvent(side, [worker], TestMapEvents.Seen(match, null).Current!.Id, ((LeadBeasts)_events.Catalogue[0].Contest).SpotOf(beast, food))).Rejection;

    private static LeadBeastsView Seen(Match match, SideId? viewer) => Assert.IsType<LeadBeastsView>(TestMapEvents.Seen(match, viewer).Current!.Contest);
}
