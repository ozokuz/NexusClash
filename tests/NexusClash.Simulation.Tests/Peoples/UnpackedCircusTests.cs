using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;
using NexusClash.Simulation.Peoples.Wishes;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Peoples;

/// <summary>The kind of people that comes into a town, wants a full house and brings joy.</summary>
public sealed class UnpackedCircusTests
{
    private static readonly NeutralPeopleRecord _circus = TestPeoples.Plain with
    {
        Id = new("loud_folk"),
        Wishes = [new FillHouse(250, 10, 4f, 16f, 2)],
        Gifts = [new BringJoy(1.1f, 1)],
    };

    private static readonly Vector3 _square = TestLongEvents.HomeOf(SideId.Cyan) + new Vector3(12f, 0f, 0f);

    [Fact]
    public void AFullHouseIsAComfortInTheNextCycleAndGuestsSeeTheTown()
    {
        (Match match, EntityId people) = TestPeoples.Settle(fogOfWar: true, _circus);
        Assert.Equal(OrderRejection.TooFarFromTown, Invite(match, SideId.Cyan, people, new Vector3(0f, 0f, 30f)));
        Assert.Equal(OrderRejection.None, Invite(match, SideId.Cyan, people, _square));
        Assert.InRange(Vector3.Distance(match.GetBuilding(TestPeoples.Seen(match, null).Building).Position, _square), 0f, 1.5f);
        Assert.Equal(OrderRejection.PeopleHaveHost, Invite(match, SideId.Orange, people, TestLongEvents.HomeOf(SideId.Orange) - new Vector3(12f, 0f, 0f)));

        EntityId hq = match.Buildings.First(building => building.Side == SideId.Cyan).Id;
        match.StageLiking(people, SideId.Orange, 1);
        Assert.False(match.Fog.IsVisibleTo(SideId.Orange, hq));
        EntityId[] crowd = Crowd(match);
        TestLongEvents.Run(match, 5f);
        Assert.True(match.Fog.IsVisibleTo(SideId.Orange, hq));
        TestKeyframes.AssertPlaysOn(match, () => TestPeoples.Begin(true, _circus), copy => TestLongEvents.Run(copy, 2f));
        TestLongEvents.Run(match, 5f);
        Assert.False(match.Fog.IsVisibleTo(SideId.Orange, hq));
        Assert.Equal(new WishProgress(10, 10, true), TestPeoples.Liking(match, SideId.Cyan).Wishes[0]);
        Assert.DoesNotContain(match.MoodCausesOf(SideId.Cyan), cause => cause.Kind == MoodCauseKind.Show);

        TestPeoples.EndCycle(match);
        TestLongEvents.Run(match, 1f);
        Assert.Equal(1, TestPeoples.Liking(match, SideId.Cyan).Liking);
        Assert.Contains(match.MoodCausesOf(SideId.Cyan), cause => cause.Kind == MoodCauseKind.Show);

        // They leave as friends in time, and let others invite them first.
        TestLongEvents.Run(match, 11f);
        TestPeoples.EndCycle(match);
        Assert.Null(TestPeoples.Seen(match, null).Stage!.Host);
        Assert.InRange(Vector3.Distance(match.GetBuilding(TestPeoples.Seen(match, null).Building).Position, TestPeoples.Home), 0f, 1f);
        Assert.Equal((2, 0), (TestPeoples.Liking(match, SideId.Cyan).Liking, TestPeoples.Liking(match, SideId.Cyan).GrudgeCycles));
        Assert.Equal(OrderRejection.PeopleJustLeft, Invite(match, SideId.Cyan, people, _square));
        Assert.All(crowd, id => Assert.True(match.GetUnit(id).IsAlive));
    }

    [Fact]
    public void FromAnEmptyBenchTheyLeaveWithACart()
    {
        (Match match, EntityId people) = TestPeoples.Settle(_circus);
        Assert.Equal(OrderRejection.None, Invite(match, SideId.Cyan, people, _square));
        match.AddCart(SideId.Cyan, match.Buildings.First(building => building.Side == SideId.Cyan).Id);

        // The cycle in which they moved in is too short to be held against anybody.
        TestPeoples.EndCycle(match);
        Assert.Equal(SideId.Cyan, TestPeoples.Seen(match, null).Stage!.Host);
        Assert.Single(match.Fleet!.Carts);
        TestPeoples.EndCycle(match);
        Assert.Null(TestPeoples.Seen(match, null).Stage!.Host);
        Assert.Empty(match.Fleet!.Carts);
        Assert.Equal((0, 3), (TestPeoples.Liking(match, SideId.Cyan).Liking, TestPeoples.Liking(match, SideId.Cyan).GrudgeCycles));
    }

    private static EntityId[] Crowd(Match match) => TestLongEvents.Units(match, SideId.Cyan, 4, _square + new Vector3(0f, 0f, 4f), match.FactionOf(SideId.Cyan).OpeningUnits[0].Unit);

    private static OrderRejection Invite(Match match, SideId side, EntityId people, Vector3 place) => TestMatches.Order(match, side, MatchOrder.ChooseAtEvent(side, people, 0, place)).Rejection;
}
