using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;
using NexusClash.Simulation.Peoples.Wishes;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Peoples;

/// <summary>The kind of people that lives by a dry river: nobody builds there, they haul over it, and once it comes back. It runs from north to south here, between the two colonies.</summary>
public sealed class DryFerryTests
{
    private const int River = 6;
    private static readonly DefinitionId _planks = TestLongEvents.Planks;
    private static readonly NeutralPeopleRecord _ferry = TestPeoples.Plain with
    {
        Id = new("ferry_folk"),
        Wishes = [new BringGoods([_planks], 5, 5), new LeaveRiverEmpty()],
        Gifts = [new HaulAcross(TestLongEvents.Rover, Count: 2, Load: 10, PutDownSeconds: 120f), new KnowRiver(1)],
        River = new RiverRecord(Width: 10f, KeepsFrom: 15f, FirstCycle: River, LastCycle: River, Harm: 500),
    };

    [Fact]
    public void ARoadThatStillLiesInTheRiverWhenTheCycleEndsIsAGrudgeAgainstWhoLaidIt()
    {
        (Match match, EntityId people) = TestPeoples.Settle(_ferry);
        match.StageLiking(people, SideId.Cyan, 4);
        match.StageLiking(people, SideId.Orange, 2);
        EntityId[] workers = TestLongEvents.Units(match, SideId.Cyan, 3, new Vector3(-6f, 0f, 9f));
        TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-10f, 0f, 12f), new GoodAmount(TestColonies.Stone, 40));
        Assert.True(TestRoads.Place(match, RoadKind.Dirt, new Vector3(-6.5f, 0f, 10.5f), new Vector3(1.5f, 0f, 10.5f), workers).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestRoads.At(match, new Vector3(1.5f, 0f, 10.5f)).Kind == RoadKind.Dirt, 60f), "The road was never laid.");
        Assert.True(TestPeoples.Liking(match, SideId.Cyan, SideId.Cyan).Wishes[1] is { IsMet: false, Have: > 0 });

        TestPeoples.EndCycle(match);
        LikingView cyan = TestPeoples.Liking(match, SideId.Cyan);
        Assert.Equal((0, 3), (cyan.Liking, cyan.GrudgeCycles));
        Assert.Equal((LikingReason.Insult, 1), (cyan.Notes[^1].Reason, cyan.Notes[^1].Wish));
        Assert.Equal((2, 0), (TestPeoples.Liking(match, SideId.Orange).Liking, TestPeoples.Liking(match, SideId.Orange).GrudgeCycles));
    }

    /// <summary>No road and no Cart: the ferrymen alone carry over, and what one has on it when it dies lies on the ground.</summary>
    [Fact]
    public void TheyHaulOverTheRiverForTheSideWithTheirFlag()
    {
        (Match match, EntityId people) = TestPeoples.Settle(_ferry);
        EntityId west = TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-10f, 0f, 8f), new GoodAmount(_planks, 60));
        EntityId east = TestLongEvents.Depot(match, SideId.Cyan, new Vector3(14f, 0f, 8f));
        match.AddLine(SideId.Cyan, west, east, _planks, null, 0);
        TestLongEvents.Run(match, 10f);
        Assert.Equal(0, TestCarts.HeldAt(match, east, _planks));

        match.StageLiking(people, SideId.Cyan, 3);
        TestLongEvents.Run(match, 25f);
        Assert.InRange(TestCarts.HeldAt(match, east, _planks), 10, 60);
        TestKeyframes.AssertPlaysOn(match, () => TestPeoples.Begin(false, _ferry), each => TestLongEvents.Run(each, 8f));

        // Without the flag they stop, and nothing is lost of what they had.
        match.StageLiking(people, SideId.Cyan, 0);
        TestLongEvents.Run(match, 1f);
        Assert.Equal(2, match.Units.Count(unit => unit.Side == SideId.Neutral));
        int brought = TestCarts.HeldAt(match, east, _planks);
        TestLongEvents.Run(match, 15f);
        Assert.Equal(brought, TestCarts.HeldAt(match, east, _planks));
    }

    /// <summary>What is aboard still arrives, then they rest, and they go on by themselves when it is over.</summary>
    [Fact]
    public void WhileNobodyComesTheyNeitherHaulNorTellOfTheRiver()
    {
        (Match match, EntityId people) = TestPeoples.Settle(_ferry);
        EntityId west = TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-10f, 0f, 8f), new GoodAmount(_planks, 200));
        EntityId east = TestLongEvents.Depot(match, SideId.Cyan, new Vector3(14f, 0f, 8f));
        match.AddLine(SideId.Cyan, west, east, _planks, null, 0);
        match.StageLiking(people, SideId.Cyan, 3);
        match.StageWeather(WeatherPhase.Calm, 100f, River - 1);
        Assert.True(TestMatches.RunUntil(match, () => match.Units.Any(unit => match.IsLadenLighter(unit.Id)), 30f));
        Assert.Equal(River, ComesIn(match)[0]);

        ((IEventHost)match).KeepAway(1);
        Assert.Equal(0, ComesIn(match)[0]);
        TestLongEvents.Run(match, 20f);
        int brought = TestCarts.HeldAt(match, east, _planks);
        Assert.True(brought > 0);
        TestLongEvents.Run(match, 20f);
        Assert.Equal(brought, TestCarts.HeldAt(match, east, _planks));
        Assert.Null(match.FindGoodsError());

        float left = TestDeals.Seen(match, SideId.Cyan).Events!.Open!.NobodyComesFor;
        Assert.True(left > 0f);
        TestLongEvents.Run(match, left + 25f);
        Assert.True(TestCarts.HeldAt(match, east, _planks) > brought);
    }

    [Fact]
    public void OnlyTheSideWithTheFlagHearsWhenTheRiverComesBackAndItTakesWhatIsThere()
    {
        (Match match, EntityId people) = TestPeoples.Settle(_ferry);
        match.StageLiking(people, SideId.Cyan, 3);
        EntityId inBed = TestLongEvents.Depot(match, SideId.Orange, new Vector3(1.5f, 0f, 12f), new GoodAmount(_planks, 20));
        EntityId onBank = TestLongEvents.Depot(match, SideId.Orange, new Vector3(14f, 0f, 12f), new GoodAmount(_planks, 20));
        EntityId walker = TestLongEvents.Units(match, SideId.Orange, 1, new Vector3(3f, 0f, -12f))[0];
        match.StageWeather(WeatherPhase.Omen, 1f, River - 2);
        Assert.Equal([0, 0, 0], ComesIn(match));
        match.StageWeather(WeatherPhase.Omen, 1f, River - 1);
        Assert.Equal([River, 0, 0], ComesIn(match));

        match.StageWeather(WeatherPhase.Omen, 1f, River);
        TestLongEvents.Run(match, 4f);
        Assert.True(TestPeoples.Seen(match, SideId.Orange).River is { IsBack: true, CameIn: River });
        Assert.DoesNotContain(match.Buildings, building => building.Id == inBed);
        Assert.Contains(match.Buildings, building => building.Id == onBank);
        Assert.Contains(match.Buildings, building => building.Id == TestPeoples.Seen(match, null).Building);
        Assert.True(match.GetUnit(walker).IsAlive);
        Assert.True(match.GetUnit(walker).Position.X > 5f, $"It stands at {match.GetUnit(walker).Position}.");
        TestPeoples.EndCycle(match);
        Assert.False(TestPeoples.Seen(match, null).River!.IsBack);
    }

    /// <summary>What Cyan, Orange and a Spectator read.</summary>
    private static int[] ComesIn(Match match) => [.. new SideId?[] { SideId.Cyan, SideId.Orange, null }.Select(viewer => TestPeoples.Seen(match, viewer).River!.ComesIn)];
}
