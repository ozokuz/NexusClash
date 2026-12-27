using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Openings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>Glades that are called one after the other: a party of each Side goes with a loaded cart, and they choose in the order they come.</summary>
public sealed class SurveyTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private const int First = 20;
    private const int Notice = 10;
    private static readonly DefinitionId _gift = new("gift");
    private static readonly DefinitionId _strip = new("strip");
    private static readonly DefinitionId _together = new("together");

    private static readonly GladesRecord _glades = new()
    {
        Covers = [new GladeCoverRecord { Id = TestGlades.Thicket, Openings = [new CutLane(5, null) { Id = new("fell") }] }],
        Catalogue =
        [
            new GladeRecord
            {
                Id = TestGlades.WarmStove,
                Sign = new("smoke"),
                Choices =
                [
                    new GladeChoiceRecord { Id = _gift, Price = [new GladePriceRecord(ShippedGoods.Wood, 5)], Effects = [new TellOfGlades(1, WaitsForCalm: true)] },
                    new GladeChoiceRecord { Id = _strip, Price = [new GladePriceRecord(ShippedGoods.Wood, 3)], Effects = [new GiveGoods([new GoodAmount(ShippedGoods.Ore, 12)])] },
                    new GladeChoiceRecord { Id = _together, Price = [new GladePriceRecord(ShippedGoods.Wood, 10)], LeastShare = 3, Effects = [new GiveGoods([new GoodAmount(ShippedGoods.Ore, 7)])] },
                ],
            },
        ],
        Survey = new GladeSurveyRecord { FirstSeconds = First, EverySeconds = 40, NoticeSeconds = Notice, StaySeconds = 20, OpenSeconds = 2, TurnSeconds = 5, MostAnswers = 2, CartLoad = 10, QuietSeconds = 3 },
    };

    [Fact]
    public void PartiesChooseInTheOrderTheyComeAndBringTheRestHome()
    {
        Match match = Begin();
        EntityId cyan = match.SpawnUnit(Cyan, TestMatches.Worker, new Vector3(-9f, 0f, 0f));
        EntityId orange = match.SpawnUnit(Orange, TestMatches.Worker, new Vector3(16f, 0f, 0f));
        EntityId glade = Called(match, 0);
        Assert.Equal(OrderRejection.NotCalled, Send(match, Cyan, cyan, glade, 10));
        TestMapEvents.RunTo(match, First - Notice + 1);
        Assert.Equal((OrderRejection.None, OrderRejection.None), (Send(match, Cyan, cyan, glade, 10), Send(match, Orange, orange, glade, 10)));
        Assert.Equal(30, Wood(match, Cyan));

        Assert.True(TestMatches.RunUntil(match, () => Seen(match, glade).IsOpen, 40f));
        Assert.Equal(OrderRejection.NotYourTurn, TestGlades.Choose(match, Orange, glade, _strip));
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, glade, _gift));
        Assert.Equal(35, Wood(match, Cyan));
        Assert.True(TestMatches.RunUntil(match, () => Seen(match, glade).Call!.Parties.Any(party => party is { Side: Orange, HasArrived: true }), 20f));
        Assert.NotEqual(OrderRejection.None, TestGlades.Choose(match, Orange, glade, _gift));
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Orange, glade, _strip));

        Assert.True(Seen(match, glade).Content!.IsOver);
        Assert.Equal((37, 52), (Wood(match, Orange), match.Goods.Available(Orange, GoodsContext.SideWide, ShippedGoods.Ore)));
        Assert.NotNull(TestDeals.Seen(match, Cyan).Glades!.Find(Called(match, 1))!.Content);
        Assert.Null(TestDeals.Seen(match, Orange).Glades!.Find(Called(match, 1))!.Content);
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>One Side puts down a part: when another pays the rest both get all of what it brings, and when nobody does the part comes home.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SidesPayForOneChoiceTogether(bool comesASecond)
    {
        Match match = Begin();
        EntityId cyan = match.SpawnUnit(Cyan, TestMatches.Worker, new Vector3(-9f, 0f, 0f));
        EntityId orange = match.SpawnUnit(Orange, TestMatches.Worker, new Vector3(16f, 0f, 0f));
        EntityId glade = Called(match, 0);
        TestMapEvents.RunTo(match, First - Notice + 1);
        Assert.Equal(OrderRejection.None, Send(match, Cyan, cyan, glade, 6));
        Assert.Equal(OrderRejection.None, Send(match, Orange, orange, glade, comesASecond ? 8 : 2));
        Assert.True(TestMatches.RunUntil(match, () => Seen(match, glade).IsOpen, 40f));
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, glade, _together));
        Assert.Equal((34, 40), (Wood(match, Cyan), Ore(match, Cyan)));
        Assert.Equal(new GladePayment(_together, Cyan, new GoodAmount(ShippedGoods.Wood, 6)), Assert.Single(Seen(match, glade).Content!.Choices.Single(choice => choice.Id == _together).Payments));

        match = TestKeyframes.AssertPlaysOn(match, Begin, each => TestMatches.RunUntil(each, () => Seen(each, glade).Call!.Parties.Any(party => party is { Side: Orange, TurnSeconds: not null }), 8f));
        Assert.Equal(comesASecond ? OrderRejection.None : OrderRejection.NotYourTurn, TestGlades.Choose(match, Orange, glade, _together));
        TestMapEvents.RunTo(match, First + 25);

        Assert.True(Seen(match, glade).Content!.IsOver);
        Assert.Equal(comesASecond ? (34, 47, 36, 47) : (40, 40, 40, 40), (Wood(match, Cyan), Ore(match, Cyan), Wood(match, Orange), Ore(match, Orange)));
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>What a Side put down that gives up is its own again: nobody else can finish the Choice with it.</summary>
    [Fact]
    public void WhoeverIsOutTakesItsPartBack()
    {
        Match match = Begin(events: null, MatchFormat.FreeForAllThree);
        EntityId cyan = match.SpawnUnit(Cyan, TestMatches.Worker, new Vector3(-9f, 0f, 0f));
        EntityId orange = match.SpawnUnit(Orange, TestMatches.Worker, new Vector3(16f, 0f, 0f));
        EntityId glade = Called(match, 0);
        TestMapEvents.RunTo(match, First - Notice + 1);
        Assert.Equal(OrderRejection.None, Send(match, Cyan, cyan, glade, 6));
        Assert.Equal(OrderRejection.None, Send(match, Orange, orange, glade, 8));
        Assert.True(TestMatches.RunUntil(match, () => Seen(match, glade).IsOpen, 40f));
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, glade, _together));

        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.Surrender(Cyan)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => Seen(match, glade).Call!.Parties.Any(party => party is { Side: Orange, TurnSeconds: not null }), 8f));
        Assert.Equal(40, Wood(match, Cyan));
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Orange, glade, _together));
        Assert.Equal(new GladePayment(_together, Orange, new GoodAmount(ShippedGoods.Wood, 8)), Assert.Single(Seen(match, glade).Content!.Choices.Single(choice => choice.Id == _together).Payments));
        Assert.Equal((40, 40), (Ore(match, Cyan), Ore(match, Orange)));
    }

    /// <summary>Whoever lets its turn pass goes home with its whole cart, and once nobody can come any more the Glade is over.</summary>
    [Fact]
    public void ATurnPassesAndACallEnds()
    {
        Match match = Begin();
        EntityId cyan = match.SpawnUnit(Cyan, TestMatches.Worker, new Vector3(-9f, 0f, 0f));
        EntityId glade = Called(match, 0);
        TestMapEvents.RunTo(match, First - Notice + 1);
        Assert.Equal(OrderRejection.None, Send(match, Cyan, cyan, glade, 10));
        Match restored = TestKeyframes.AssertPlaysOn(match, Begin, each => TestMapEvents.RunTo(each, First + 21));
        Assert.Equal((true, 40, 0), (Seen(restored, glade).Content!.IsOver, Wood(restored, Cyan), Seen(restored, glade).Call!.Parties.Count));
        Assert.Null(restored.FindGoodsError());
    }

    /// <summary>Everybody hears of a call at the same time, and never within a few seconds of the call of a Map event.</summary>
    [Fact]
    public void CallsKeepAwayFromMapEvents()
    {
        Match match = Begin(TestMapEvents.Several(3));
        List<TickEvent> heard = [];
        TestMatches.RunUntil(match, () => false, 100f, heard);
        long[] calls = [.. heard.OfType<GladeCalled>().Select(each => each.Tick)];
        long[] events = [.. heard.OfType<MapEventTurned>().Select(each => each.Tick)];
        Assert.Equal(2, calls.Length);
        Assert.NotEmpty(events);
        Assert.All(calls, call => Assert.All(events, each => Assert.True(SimMath.Abs(each - call) >= 3 * TickRate.TicksPerSecond)));
    }

    private static Match Begin() => Begin(events: null);

    private static Match Begin(MapEventsRecord? events, MatchFormat format = MatchFormat.OneVsOne)
    {
        Match match = TestMapEvents.OnFlatGround(events, format, glades: _glades);
        match.AddGlade(new Vector3(2f, 0f, 0f), TestGlades.WarmStove, TestGlades.Thicket, cells: 10);
        match.AddGlade(new Vector3(0f, 0f, -20f), TestGlades.WarmStove, TestGlades.Thicket, cells: 10);
        return match;
    }

    /// <summary>The Glade that is called as number <paramref name="index"/>.</summary>
    private static EntityId Called(Match match, int index) => match.Glades.OrderBy(glade => glade.CallAt).ElementAt(index).Id;

    private static GladeView Seen(Match match, EntityId glade) => TestDeals.Seen(match, null).Glades!.Find(glade)!;

    private static OrderRejection Send(Match match, SideId side, EntityId unit, EntityId glade, int amount) => TestMatches.Order(match, side, MatchOrder.SendSurvey(side, unit, glade, ShippedGoods.Wood, amount)).Rejection;

    private static int Ore(Match match, SideId side) => match.Goods.Available(side, GoodsContext.SideWide, ShippedGoods.Ore);

    private static int Wood(Match match, SideId side) => match.Goods.Available(side, GoodsContext.SideWide, ShippedGoods.Wood);
}
