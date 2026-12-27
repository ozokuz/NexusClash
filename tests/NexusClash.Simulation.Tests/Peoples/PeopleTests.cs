using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Peoples;

/// <summary>What holds for every neutral people, whatever it wants: how it comes to like a Side, when a flag goes up, and what it costs to attack it.</summary>
public sealed class PeopleTests
{
    private static readonly NeutralPeopleRecord _others = TestPeoples.Plain with { Id = new("other_folk") };

    [Fact]
    public void WhoeverBringsWhatTheyWantIsLikedMoreAfterEachCycleAndFliesTheirFlag()
    {
        (Match match, EntityId people) = TestPeoples.Settle(TestPeoples.Plain);
        for (int cycle = 1; cycle <= 3; cycle++)
        {
            Assert.Equal(cycle - 1, TestPeoples.Liking(match, SideId.Cyan).Liking);
            Assert.Null(TestPeoples.Seen(match, null).Flag);
            TestPeoples.Bring(match, SideId.Cyan, people, TestLongEvents.Planks, 8);
            Assert.Equal([new WishProgress(5, 5, true)], TestPeoples.Liking(match, SideId.Cyan, SideId.Cyan).Wishes);
            TestPeoples.EndCycle(match);
        }

        // What everybody knows, and what only the Side itself does.
        PeopleView seen = TestPeoples.Seen(match, SideId.Orange);
        Assert.Equal(SideId.Cyan, seen.Flag);
        LikingView liking = seen.Likings.Single(each => each.Side == SideId.Cyan);
        Assert.Equal((3, 0), (liking.Liking, liking.GrudgeCycles));
        Assert.Equal([new(2, LikingReason.WishesMet, 1), new(3, LikingReason.WishesMet, 2), new(4, LikingReason.WishesMet, 3)], liking.Notes);
        Assert.Empty(liking.Wishes);
        Assert.Equal((3, 0), (match.RenownOf(SideId.Cyan), match.RenownOf(SideId.Orange)));

        // The flag goes to whoever they like better, and its Renown with it. Who had it keeps it for as long as nobody is ahead.
        match.StageLiking(people, SideId.Orange, 3);
        Assert.Equal(SideId.Cyan, TestPeoples.Seen(match, null).Flag);
        match.StageLiking(people, SideId.Orange, 4);
        Assert.Equal(SideId.Orange, TestPeoples.Seen(match, null).Flag);
        Assert.Equal((0, 3), (match.RenownOf(SideId.Cyan), match.RenownOf(SideId.Orange)));
    }

    [Fact]
    public void AnAttackCostsRenownAndTheFriendshipOfAllPeoplesForThreeCycles()
    {
        (Match match, EntityId people) = TestPeoples.Settle(TestPeoples.Plain, _others);
        match.StagePeople(_others.Id, new Vector3(1.5f, 0f, 24.5f));
        match.StageLiking(people, SideId.Cyan, 5);
        EntityId hut = TestPeoples.Seen(match, null).Building;
        TestDamage.Deal(match, hut, 50, by: SideId.Cyan);
        Assert.Equal(-1, match.RenownOf(SideId.Cyan));
        Assert.Null(TestPeoples.Seen(match, null).Flag);
        Assert.Equal((0, LikingReason.AttackedThem), (TestPeoples.Liking(match, SideId.Cyan).Liking, TestPeoples.Liking(match, SideId.Cyan).Notes[^1].Reason));
        Assert.Equal(LikingReason.AttackedOthers, TestPeoples.Liking(match, SideId.Cyan, index: 1).Notes[^1].Reason);

        // Laid low it gives its crates once, and there is nothing left to attack. The next cycle finds it whole again.
        TestDamage.Deal(match, hut, 148, by: SideId.Cyan);
        Assert.Equal(0, TestLongEvents.OnGround(match)[TestLongEvents.Planks]);
        TestDamage.QueueDestroy(match, hut, by: SideId.Cyan);
        TestLongEvents.Run(match, 1f);
        Assert.Equal(12, TestLongEvents.OnGround(match)[TestLongEvents.Planks]);
        Assert.Equal(1, match.GetBuilding(hut).Hp);
        Assert.Equal(-1, match.RenownOf(SideId.Cyan));
        TestPeoples.EndCycle(match);
        Assert.Equal(match.GetBuilding(hut).MaxHp, match.GetBuilding(hut).Hp);

        // They take nothing until three whole cycles went by.
        Assert.Equal(3, TestPeoples.Liking(match, SideId.Cyan).GrudgeCycles);
        EntityId[] worker = TestLongEvents.Units(match, SideId.Cyan, 1, new Vector3(-5f, 0f, 3f));
        TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-9f, 0f, 0f), new GoodAmount(TestLongEvents.Planks, 20));
        Assert.NotEqual(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.DeliverToEvent(SideId.Cyan, worker, people, TestLongEvents.Planks)).Rejection);
        TestPeoples.EndCycle(match);
        TestPeoples.EndCycle(match);
        Assert.Equal(1, TestPeoples.Liking(match, SideId.Cyan).GrudgeCycles);
        TestPeoples.EndCycle(match);
        Assert.Equal((0, LikingReason.Forgave), (TestPeoples.Liking(match, SideId.Cyan).GrudgeCycles, TestPeoples.Liking(match, SideId.Cyan).Notes[^1].Reason));
    }

    [Fact]
    public void AMatchGoesOnFromAKeyframeAndAGuestSeesWhatIsSent()
    {
        (Match match, EntityId people) = TestPeoples.Settle(TestPeoples.Plain);
        match.StageLiking(people, SideId.Orange, 3);
        TestPeoples.Bring(match, SideId.Cyan, people, TestLongEvents.Planks, 3);
        PacketWriter writer = new();
        MatchViewCodec.Write(writer, TestDeals.Seen(match, SideId.Cyan));
        Assert.Equal(TestDeals.Seen(match, SideId.Cyan).Peoples, MatchViewCodec.Read(new PacketReader(writer.ToArray())).Peoples);
        TestKeyframes.AssertPlaysOn(match, () => TestPeoples.Begin(false, TestPeoples.Plain), TestPeoples.EndCycle);
    }

    [Fact]
    public void TheFlagOfASideThatIsOutComesDown()
    {
        (Match match, EntityId people) = TestPeoples.Settle(TestPeoples.Plain);
        match.StageLiking(people, SideId.Cyan, 5);
        match.StageLiking(people, SideId.Orange, 3);
        Assert.Equal(SideId.Cyan, TestPeoples.Seen(match, null).Flag);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.Surrender(SideId.Cyan));
        TestMatches.RunTicks(match, 2);
        Assert.NotEqual(SideId.Cyan, TestPeoples.Seen(match, null).Flag);
    }
}
