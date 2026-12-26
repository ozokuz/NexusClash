using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Stalled Colossus: whoever fires it most drives it, once.</summary>
public sealed class ColossusTests
{
    private static readonly DefinitionId _coal = new("coal");
    private static readonly DriveHulk _colossus = new([_coal, new("gas")], Fuel: 6, PerTrip: 5, DrawSeconds: 20, MostLegs: 2, WalkSeconds: 60, Speed: 4f, Tread: 2f, Stamp: 2000, Wreck: [new(new("metal"), 12)], LeastHelp: 2, HelpRenown: 1);

    [Fact]
    public void WhoeverGaveMostDrawsItsWayAndItStampsOnEverythingThereButTheHq()
    {
        Match match = Open();
        EntityId ours = TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-14f, 0f, 0f), new GoodAmount(_coal, 10));
        EntityId theirs = TestLongEvents.Depot(match, SideId.Orange, new Vector3(24f, 0f, 0f), new GoodAmount(_coal, 2));
        Bring(match, SideId.Orange, new Vector3(20f, 0f, 0f));
        TestLongEvents.Run(match, 14f);
        Bring(match, SideId.Cyan, new Vector3(-8f, 0f, 0f));
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Phase == (int)HulkPhase.Waits, 60f));
        Assert.Equal(SideId.Cyan, Seen(match).Parts[0].Side);
        Assert.Equal((0, 1), (match.RenownOf(SideId.Cyan), match.RenownOf(SideId.Orange)));
        Assert.Equal(OrderRejection.NotYoursToSay, TestLongEvents.Choose(match, SideId.Orange, DriveHulk.GoThere, default));
        Assert.Equal(OrderRejection.None, TestLongEvents.Choose(match, SideId.Cyan, DriveHulk.GoThere, TestLongEvents.HomeOf(SideId.Orange)));
        Assert.Equal(OrderRejection.None, TestLongEvents.Choose(match, SideId.Cyan, DriveHulk.SetOut));
        TestLongEvents.Run(match, 12f);

        Assert.DoesNotContain(match.Buildings, building => building.Id == theirs && building.IsAlive);
        Assert.Contains(match.Buildings, building => building.Id == ours && building.IsAlive);
        Assert.Contains(match.Buildings, building => building.Side == SideId.Orange && match.Definitions.GetBuilding(building.Definition).IsHq && building.Hp == building.MaxHp);
        Assert.Null(match.CurrentEvent?.Contest);
        Assert.Equal(12, TestLongEvents.OnGround(match)[new DefinitionId("metal")]);
    }

    [Fact]
    public void WhoeverPromisedToHelpAndGaveNothingLosesRenown()
    {
        Match match = Open(seconds: 30);
        OfferCard card = match.Dealings!.Cards.Single(each => each.Terms.To == SideId.Orange);
        Assert.Null(card.From);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.AnswerOffer(SideId.Orange, card.Id, isYes: true)).Rejection);
        Assert.Equal(FieldContest.WillHelp, Seen(match).Sides.Single(side => side.Side == SideId.Orange).Said);
        TestLongEvents.Run(match, 32f);
        Assert.Equal((-1, 0), (match.RenownOf(SideId.Orange), match.RenownOf(SideId.Cyan)));
        Assert.Empty(match.Dealings.Cards);
    }

    private static Match Open(int seconds = 240) => TestLongEvents.Open(TestLongEvents.Of(_colossus, seconds) with { StaysOpen = true });

    private static void Bring(Match match, SideId side, Vector3 from) => Assert.Equal(OrderRejection.None, TestLongEvents.Deliver(match, side, _coal, TestLongEvents.Units(match, side, 1, from)));

    private static FieldView Seen(Match match) => TestLongEvents.Seen<FieldView>(match, null);
}
