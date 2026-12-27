using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;
using NexusClash.Simulation.Peoples.Wishes;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Peoples;

/// <summary>The kind of people that hears complaints: about what really happened, late, and rightly.</summary>
public sealed class SlowCourtTests
{
    private static readonly NeutralPeopleRecord _court = TestPeoples.Plain with
    {
        Id = new("stone_folk"),
        Wishes = [new BringGoods([TestLongEvents.Planks], 5, 5), new BringCase(2, 3, TestLongEvents.Planks, 10, 2, 1)],
        Gifts = [new HearSooner(1)],
    };

    [Fact]
    public void WhoeverRobbedAnotherPaysDoubleTwoCyclesLater()
    {
        (Match match, EntityId people) = TestPeoples.Settle(_court);
        Rob(match);

        // They hear nobody who brought nothing.
        Assert.Equal(OrderRejection.PeopleWantGoodsFirst, Say(match, SideId.Orange, people, CourtAnswer.Complain(SideId.Cyan, OffenceKind.Robbed)));
        TestPeoples.Bring(match, SideId.Orange, people, TestLongEvents.Planks, 5);
        Assert.Equal([new Offence(OffenceKind.Robbed, SideId.Cyan, SideId.Orange, TestLongEvents.Planks, 6, 1)], Of(match, SideId.Orange).Offences);
        Assert.Empty(Of(match, SideId.Cyan).Offences);
        Assert.Equal(OrderRejection.None, Say(match, SideId.Orange, people, CourtAnswer.Complain(SideId.Cyan, OffenceKind.Robbed)));

        // The accused knows at once, and how long it has got.
        Assert.Equal(2, Assert.Single(Of(match, SideId.Cyan).Cases).Cycles);
        PacketWriter writer = new();
        MatchViewCodec.Write(writer, TestDeals.Seen(match, SideId.Cyan));
        Assert.Equal(TestPeoples.Seen(match, SideId.Cyan), MatchViewCodec.Read(new PacketReader(writer.ToArray())).Peoples[0]);
        TestPeoples.EndCycle(match);
        Assert.Equal(1, TestPeoples.Liking(match, SideId.Orange).Liking);
        Assert.Equal(0, match.RenownOf(SideId.Cyan));
        int before = Has(match, SideId.Orange);
        TestKeyframes.AssertPlaysOn(match, () => TestPeoples.Begin(false, _court), TestPeoples.EndCycle);
        Assert.Equal(-1, match.RenownOf(SideId.Cyan));

        // It pays what it has, and the rest as soon as it has more.
        int paid = Has(match, SideId.Orange) - before;
        Assert.Equal(12 - paid, Of(match, SideId.Cyan).Debts.Sum(debt => debt.Amount));
        TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-30f, 0f, 20f), new GoodAmount(TestLongEvents.Planks, 40));
        TestLongEvents.Run(match, 2f);
        Assert.Equal(before + 12, Has(match, SideId.Orange));
        Assert.Empty(Of(match, SideId.Cyan).Debts);
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void AComplaintCanBeSettledForWhatTheOffenceCost()
    {
        (Match match, EntityId people) = TestPeoples.Settle(_court);
        Rob(match);
        TestPeoples.Bring(match, SideId.Orange, people, TestLongEvents.Planks, 5);
        Say(match, SideId.Orange, people, CourtAnswer.Complain(SideId.Cyan, OffenceKind.Robbed));
        EntityId complaint = Of(match, SideId.Cyan).Cases[0].Case.Id;
        TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-30f, 0f, 20f), new GoodAmount(TestLongEvents.Planks, 40));
        int before = Has(match, SideId.Orange);
        Assert.Equal(OrderRejection.NotAChoiceThere, Say(match, SideId.Orange, people, CourtAnswer.Settle(complaint)));
        Assert.Equal(OrderRejection.None, Say(match, SideId.Cyan, people, CourtAnswer.Settle(complaint)));
        Assert.Equal(before + 6, Has(match, SideId.Orange));
        TestPeoples.EndCycle(match);
        TestPeoples.EndCycle(match);
        Assert.Equal(0, match.RenownOf(SideId.Cyan));
    }

    [Fact]
    public void AComplaintWithoutACaseIsAGrudgeAndCostsWhoeverMadeIt()
    {
        (Match match, EntityId people) = TestPeoples.Settle(_court);
        TestPeoples.Bring(match, SideId.Orange, people, TestLongEvents.Planks, 5);
        Assert.Equal(OrderRejection.None, Say(match, SideId.Orange, people, CourtAnswer.Complain(SideId.Cyan, OffenceKind.Robbed)));
        Assert.Equal((0, 4), (TestPeoples.Liking(match, SideId.Orange).Liking, TestPeoples.Liking(match, SideId.Orange).GrudgeCycles));
        Assert.Equal((LikingReason.Insult, 1), (TestPeoples.Liking(match, SideId.Orange).Notes[^1].Reason, TestPeoples.Liking(match, SideId.Orange).Notes[^1].Wish));
        Assert.Equal((SideId.Orange, SideId.Cyan, 20), Of(match, SideId.Orange).Debts.Select(debt => (debt.From, debt.To, debt.Amount)).Single());
    }

    private static OrderRejection Say(Match match, SideId side, EntityId people, int answer) => TestMatches.Order(match, side, MatchOrder.ChooseAtEvent(side, people, answer)).Rejection;

    private static CourtView Of(Match match, SideId viewer) => Assert.IsType<CourtView>(TestPeoples.Seen(match, viewer).Court);

    private static int Has(Match match, SideId side) => TestMatches.GoodsOf(match, side)[TestLongEvents.Planks];

    /// <summary>A thief of Cyan takes 6 Planks from a Depot of Orange that has 40.</summary>
    private static void Rob(Match match)
    {
        EntityId depot = TestLongEvents.Depot(match, SideId.Orange, new Vector3(20f, 0f, 20f), new GoodAmount(TestLongEvents.Planks, 40));
        EntityId thief = TestLongEvents.Units(match, SideId.Cyan, 1, new Vector3(16f, 0f, 20f), TestLongEvents.Thief)[0];
        TestThieves.StealFrom(match, thief, depot);
    }
}
