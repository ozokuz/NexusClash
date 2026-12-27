using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Forbidden;

/// <summary>Relics, with the Honest Bell out of the Empty Court.</summary>
public sealed class RelicTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>Fighters break the bench. Whoever carries the Relic dies on the way, it lies there, and a Worker of the other Side brings it home, where it works.</summary>
    [Fact]
    public void ItLiesWhereItsCarrierDiedForAnybody()
    {
        Match match = TestPerils.Opened("empty_court");
        BreakTheBench(match);
        EntityId carrier = TestGlades.Workers(match, Cyan, 1)[0];
        Assert.Equal(OrderRejection.None, Carry(match, Cyan, carrier));
        Assert.True(TestMatches.RunUntil(match, () => TheRelic(match).Carrier == carrier, 60f), "Nobody ever picked it up.");
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        match.Submit(Cyan, MatchOrder.DebugDestroy(Cyan, carrier));
        TestMatches.RunTicks(match, 2);
        GladeBurdenView left = TheRelic(match);
        Assert.True(left.Carrier.IsNone && left.At.IsNone && !left.IsAtWork);

        EntityId finder = match.SpawnUnit(Orange, TestColonies.WorkerOf(match), left.Position + new Vector3(2f, 0f, 0f));
        Assert.Equal(OrderRejection.None, Carry(match, Orange, finder));
        Assert.True(TestMatches.RunUntil(match, () => TheRelic(match).IsAtWork, 120f), "It never came home.");
        Assert.Equal(Orange, TheRelic(match).Side);
    }

    /// <summary>A thief stands at the building for a while. Its owner hears of it when it is gone, and it works for the thief once it is home.</summary>
    [Fact]
    public void ItCanBeStolenOutOfABuilding()
    {
        Match match = AtHome();
        EntityId home = TheRelic(match).At;
        EntityId thief = match.SpawnUnit(Orange, TestColonies.WorkerOf(match), TheRelic(match).Position + new Vector3(-2f, 0f, 0f));
        Assert.Equal(OrderRejection.None, Carry(match, Orange, thief));
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
        Assert.True(TheRelic(match) is { IsAtWork: true, IsBeingStolen: true } still && still.At == home);

        List<TickEvent> events = [];
        Assert.True(TestMatches.RunUntil(match, () => TheRelic(match).Carrier == thief, 30f, events), "It was never stolen.");
        Assert.Equal(Orange, Assert.Single(events.OfType<RelicStolen>()).By);
        Assert.True(TestMatches.RunUntil(match, () => TheRelic(match) is { IsAtWork: true, Side: Orange }, 120f), "It never works for the thief.");
    }

    /// <summary>Of two at home only the one that came last works, and the other does again as soon as somebody lifts that one.</summary>
    [Fact]
    public void OnlyTheLastOneWorks()
    {
        Match match = AtHome();
        EntityId bell = TheRelic(match).Id;
        BurdenRecord coat = match.Mode.Glades!.Catalogue.SelectMany(glade => glade.AllEffects).OfType<HandOutRelic>().SelectMany(effect => effect.Relics).First(relic => relic.Id == new DefinitionId("empty_coat"));
        ((IEventHost)match).HandOutRelic(new ContestResult([new ContestStanding(Cyan, 1, 1)]) { Glade = match.Glades[0] }, new HandOutRelic([coat]));
        EntityId second = TestPerils.Burdens(match).Single(relic => relic.Id != bell).Id;
        EntityId carrier = TestGlades.Workers(match, Cyan, 1)[0];
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.CarryBurden(Cyan, [carrier], second)).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => AtWork(match) == second, 120f), "The second never worked.");

        EntityId thief = match.SpawnUnit(Orange, TestColonies.WorkerOf(match), TestPerils.Burdens(match).Single(relic => relic.Id == second).Position + new Vector3(-2f, 0f, 0f));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Orange, MatchOrder.CarryBurden(Orange, [thief], second)).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => AtWork(match) == bell, 60f), "The first never worked again.");
    }

    private static EntityId AtWork(Match match) => Assert.Single(TestPerils.Burdens(match), relic => relic.IsAtWork).Id;

    /// <summary>The bell tells its owner of a rival in the Fog, and every rival of its owner's fighters when they leave.</summary>
    [Fact]
    public void TheBellRingsBothWays()
    {
        Match match = AtHome();
        List<TickEvent> events = [];
        TestMatches.RunUntil(match, () => false, 3f, events);
        Assert.Empty(events.OfType<RelicRang>());

        Vector3 bell = TheRelic(match).Position;
        EntityId rival = match.SpawnUnit(Orange, TestColonies.WorkerOf(match), bell + new Vector3(0f, 0f, 15f));
        TestMatches.RunUntil(match, () => false, 1f, events);
        Assert.Equal(Cyan, Assert.Single(events.OfType<RelicRang>()).Side);
        match.Submit(Orange, MatchOrder.DebugDestroy(Orange, rival));

        events.Clear();
        EntityId fighter = match.SpawnUnit(Cyan, TestPerils.Guard, bell + new Vector3(23f, 0f, 8f));
        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, Cyan, [fighter], bell + new Vector3(34f, 0f, 8f), 0f, 0.5f)).Succeeded);
        TestMatches.RunUntil(match, () => false, 8f, events);
        Assert.Equal(Orange, Assert.Single(events.OfType<RelicRang>()).Side);
    }

    /// <summary>A rival wraps the bell in Cloth: it keeps quiet, and its owner isn't told, but one of its own who looks at it hears it again.</summary>
    [Fact]
    public void AWrappedBellKeepsQuietUntilSomebodyLooks()
    {
        Match match = AtHome();
        EntityId bell = TheRelic(match).Id;
        EntityId rival = match.SpawnUnit(Orange, TestColonies.WorkerOf(match), TheRelic(match).Position + new Vector3(-2f, 0f, 0f));
        OrderRejection Wrap(SideId side, EntityId unit) => TestMatches.Order(match, side, MatchOrder.WrapRelic(side, [unit], bell)).Rejection;
        Assert.Equal(OrderRejection.NotEnoughGoods, Wrap(Orange, rival));
        match.Goods.Deposit(Orange, GoodsContext.SideWide, new("cloth"), 5);
        Assert.Equal(OrderRejection.None, Wrap(Orange, rival));
        GladeBurdenView SeenBy(SideId side) => TestDeals.Seen(match, side).Glades!.Burdens.Single(burden => burden.Id == bell);
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        Assert.False(SeenBy(Cyan).IsBeingStolen);
        Assert.True(TestMatches.RunUntil(match, () => SeenBy(Orange).IsWrapped, 40f), "It was never wrapped.");
        Assert.True(SeenBy(Cyan) is { IsWrapped: false, IsAtWork: true });
        List<TickEvent> events = [];
        TestMatches.RunUntil(match, () => false, 25f, events);
        Assert.Empty(events.OfType<RelicRang>());

        Assert.Equal(OrderRejection.None, Wrap(Cyan, TestGlades.Workers(match, Cyan, 1)[0]));
        Assert.True(TestMatches.RunUntil(match, () => events.OfType<RelicRang>().Any(), 60f, events), "It never rang again.");
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>In Short Economy nobody can steal it, but it can be bought once it is for sale, and it names whoever plays a Scheme on its owner.</summary>
    [Fact]
    public void WhereOnlyCartsGoItIsSold()
    {
        Match match = TestGlades.BeginShort(new("empty_court"));
        TestGlades.AnswerShort(match, Cyan, new("bench"));
        GladeBurdenView bell = TheRelic(match);
        Assert.True(bell is { IsAtWork: true, Side: Cyan });
        Assert.Equal(OrderRejection.NotForSale, TestMatches.Order(match, Orange, MatchOrder.BuyRelic(Orange, bell.Id)).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.OfferRelic(Cyan, bell.Id, isForSale: true)).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Orange, MatchOrder.BuyRelic(Orange, bell.Id)).Rejection);
        Assert.True(TheRelic(match) is { IsAtWork: true, IsForSale: false, Side: Orange });

        SchemeRecord scheme = match.Mode.Economy!.Schemes!.Catalogue.First(each => each.Card.Target == CardTargetKind.RivalSide);
        match.BackMarket!.PocketOf(Cyan).Add(new HeldScheme(scheme.Card.Id, Credits.Of(100)));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.PlaySchemeOnSide(Cyan, scheme.Card.Id, Orange)).Rejection);
        Assert.Equal(Cyan, Assert.Single(TestDeals.Seen(match, Orange).Market!.Ticker.OfType<SenderExposed>()).Side);
    }

    private static Match AtHome()
    {
        Match match = TestPerils.Opened("empty_court");
        BreakTheBench(match);
        Assert.Equal(OrderRejection.None, Carry(match, Cyan, TestGlades.Workers(match, Cyan, 1)[0]));
        Assert.True(TestMatches.RunUntil(match, () => TheRelic(match).IsAtWork, 120f), "It never came home.");
        return match;
    }

    private static void BreakTheBench(Match match)
    {
        EntityId[] fighters = [.. Enumerable.Range(0, 12).Select(i => match.SpawnUnit(Cyan, TestPerils.Guard, TestGlades.Edge(Cyan) + new Vector3(2f, 0f, i - 6f)))];
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.ForceGlade(Cyan, fighters, match.Glades[0].Id, new("bench"))).Rejection);
        TestPerils.WaitForAnswer(match, "bench", 120f);
        foreach (EntityId fighter in fighters)
        {
            match.Submit(Cyan, MatchOrder.DebugDestroy(Cyan, fighter));
        }

        TestMatches.RunTicks(match, 1);
    }

    private static OrderRejection Carry(Match match, SideId side, EntityId worker) => TestMatches.Order(match, side, MatchOrder.CarryBurden(side, [worker], TheRelic(match).Id)).Rejection;

    private static GladeBurdenView TheRelic(Match match) => Assert.Single(TestPerils.Burdens(match));
}
