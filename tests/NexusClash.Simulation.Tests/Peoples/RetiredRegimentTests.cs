using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;
using NexusClash.Simulation.Peoples.Wishes;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Peoples;

/// <summary>The kind of people that has seen enough war, and sits down between two armies once.</summary>
public sealed class RetiredRegimentTests
{
    private static readonly NeutralPeopleRecord _regiment = TestPeoples.Plain with
    {
        Id = new("quiet_folk"),
        Wishes = [new BringGoods([TestLongEvents.Planks], 5, 5), new KeepQuiet(15f)],
        Gifts = [new StandBetween(20, 30, 5f)],
    };

    [Fact]
    public void AFightInTheValleyIsAGrudgeAgainstWhoeverAttackedFirst()
    {
        (Match match, _) = TestPeoples.Settle(_regiment);
        EntityId cyan = TestLongEvents.Units(match, SideId.Cyan, 1, new Vector3(-8f, 0f, 6f))[0];
        EntityId orange = TestLongEvents.Units(match, SideId.Orange, 1, new Vector3(10f, 0f, 6f))[0];
        EntityId far = TestLongEvents.Units(match, SideId.Orange, 1, new Vector3(30f, 0f, 30f))[0];
        TestDamage.Deal(match, far, 1, by: SideId.Cyan);
        Assert.Equal([true, true], IsQuiet(match));
        TestDamage.Deal(match, cyan, 1, by: SideId.Orange);
        TestDamage.Deal(match, orange, 1, by: SideId.Cyan);
        Assert.Equal([false, false], IsQuiet(match));
        TestPeoples.EndCycle(match);
        Assert.Equal((0, 3), (TestPeoples.Liking(match, SideId.Cyan).GrudgeCycles, TestPeoples.Liking(match, SideId.Orange).GrudgeCycles));
        Assert.Equal([true, true], IsQuiet(match));
    }

    [Fact]
    public void OnceForEachFlagTheyMakeAPlaceWhereNobodyFights()
    {
        (Match match, EntityId people) = TestPeoples.Settle(_regiment);
        Vector3 place = new(-10f, 0f, 20f);
        Assert.Equal(OrderRejection.NotYoursToSay, Send(match, SideId.Cyan, people, place));
        match.StageLiking(people, SideId.Cyan, 3);
        Assert.True(TestPeoples.Seen(match, SideId.Orange).Truce!.IsReady);
        Assert.Equal(OrderRejection.None, Send(match, SideId.Cyan, people, place));
        Assert.Equal(OrderRejection.PeopleStoodUp, Send(match, SideId.Cyan, people, place));

        EntityId guest = TestLongEvents.Units(match, SideId.Cyan, 1, place)[0];
        TestLongEvents.Run(match, 18f);
        Assert.Equal(RingKind.None, match.GetUnit(guest).Ring);
        TestKeyframes.AssertPlaysOn(match, () => TestPeoples.Begin(false, _regiment), match => TestLongEvents.Run(match, 5f));
        TestLongEvents.Run(match, 4f);
        Assert.Equal(RingKind.WhiteStones, match.GetUnit(guest).Ring);
        Assert.All(match.Peoples[0].Folk, id => Assert.InRange(Vector3.Distance(match.GetUnit(id).Position, place), 0f, 5f));
        TestLongEvents.Run(match, 30f);
        Assert.Equal(RingKind.None, match.GetUnit(guest).Ring);
        Assert.Null(TestPeoples.Seen(match, SideId.Orange).Truce!.Place);

        // Another flag, another time.
        match.StageLiking(people, SideId.Orange, 4);
        Assert.True(TestPeoples.Seen(match, SideId.Orange).Truce!.IsReady);

        // While nobody comes they stay at home.
        ((IEventHost)match).KeepAway(1);
        Assert.False(TestPeoples.Seen(match, SideId.Orange).Truce!.IsReady);
        Assert.Equal(OrderRejection.PeopleGiveNothing, Send(match, SideId.Orange, people, place));
        TestLongEvents.Run(match, TestDeals.Seen(match, SideId.Orange).Events!.Open!.NobodyComesFor + 0.1f);
        Assert.Equal(OrderRejection.None, Send(match, SideId.Orange, people, place));
    }

    private static bool[] IsQuiet(Match match) => [.. new[] { SideId.Cyan, SideId.Orange }.Select(side => TestPeoples.Liking(match, side).Wishes[1].IsMet)];

    private static OrderRejection Send(Match match, SideId side, EntityId people, Vector3 place) => TestMatches.Order(match, side, MatchOrder.ChooseAtEvent(side, people, 0, place)).Rejection;
}
