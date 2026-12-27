using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Peoples;

/// <summary>Envoys (<see cref="SendEnvoys"/>): what a gift buys at a settlement, and what sends an envoy home.</summary>
public sealed class EnvoyTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private static readonly DefinitionId _tools = new("tools");
    private static readonly DefinitionId _bread = new("bread");

    [Fact]
    public void AnEnvoySpeaksForItsSideUntilARivalBringsMore()
    {
        (Match match, EntityId people) = Begin();
        Assert.Equal(OrderRejection.GiftTooSmall, Send(match, Cyan, people, _tools, 5).Rejection);
        (EntityId cyan, OrderRejection rejection) = Send(match, Cyan, people, _tools, 6);
        Assert.Equal(OrderRejection.None, rejection);
        TestLongEvents.Run(match, 20f);
        Assert.Equal(new EnvoyView(Cyan, cyan, _tools, 6, 1), TestPeoples.Seen(match, Orange).Envoy);

        // A liking of 2 is one short of a flag without it.
        match.StageLiking(people, Cyan, 2);
        TestPeoples.EndCycle(match);
        Assert.Equal(Cyan, TestPeoples.Seen(match, null).Flag);

        // It wants for nothing, whatever becomes of its Side, and does nothing else.
        match.GetUnit(cyan).TicksToMeal = 1;
        TestLongEvents.Run(match, 5f);
        Assert.True(match.GetUnit(cyan).TicksToMeal > TickRate.TicksPerSecond);
        TestKeyframes.AssertPlaysOn(match, () => TestPeoples.Begin(false, TestPeoples.Plain), playing => TestLongEvents.Run(playing, 2f));

        Assert.Equal(OrderRejection.GiftTooSmall, Send(match, Orange, people, _bread, 6).Rejection);
        Assert.Equal(OrderRejection.None, Send(match, Orange, people, _bread, 7).Rejection);
        TestLongEvents.Run(match, 20f);
        Assert.Equal((Orange, 7), (TestPeoples.Seen(match, null).Envoy!.Side, TestPeoples.Seen(match, null).Envoy!.Amount));
        TestPeoples.EndCycle(match);
        Assert.Null(TestPeoples.Seen(match, null).Flag);
        Assert.Equal(OrderRejection.SameGiftAgain, Send(match, Cyan, people, _tools, 8).Rejection);
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void AFavourShutsTheGateToARivalUntilTheNextCycleIsOver()
    {
        (Match match, EntityId people) = Begin();
        Assert.Equal(OrderRejection.NoEnvoyThere, Ask(match, people, FavourKind.Gate, Orange));
        Send(match, Cyan, people, _tools, 6);
        TestLongEvents.Run(match, 20f);
        TestPeoples.Bring(match, Orange, people, TestLongEvents.Planks, 5);
        Assert.Equal(OrderRejection.InvalidOrder, Ask(match, people, FavourKind.Gate, Cyan));
        Assert.Equal(OrderRejection.None, Ask(match, people, FavourKind.Gate, Orange));
        Assert.Equal(OrderRejection.NoFavourLeft, Ask(match, people, FavourKind.Shelter));

        EntityId[] worker = TestLongEvents.Units(match, Orange, 1, new Vector3(12f, 0f, 4f));
        Assert.Equal(OrderRejection.PeopleShutGate, TestMatches.Order(match, Orange, MatchOrder.DeliverToEvent(Orange, worker, people, TestLongEvents.Planks)).Rejection);
        TestPeoples.EndCycle(match);
        Assert.Equal(0, TestPeoples.Liking(match, Orange).Liking);
        TestPeoples.EndCycle(match);
        Assert.Empty(TestPeoples.Seen(match, null).Favours);
        TestPeoples.Bring(match, Orange, people, TestLongEvents.Planks, 5);
        TestPeoples.EndCycle(match);
        Assert.Equal(1, TestPeoples.Liking(match, Orange).Liking);
    }

    [Fact]
    public void AShelterKeepsEverybodyDryThereAndOnlyInThisStorm()
    {
        (Match match, EntityId people) = Begin();
        Send(match, Cyan, people, _tools, 6);
        TestLongEvents.Run(match, 20f);
        Assert.Equal(OrderRejection.None, Ask(match, people, FavourKind.Shelter));
        EntityId[] near = [.. new[] { Cyan, Orange }.SelectMany(side => TestLongEvents.Units(match, side, 1, TestPeoples.Home + new Vector3(side == Cyan ? -6f : 6f, 0f, 7f)))];
        Assert.Equal((true, false), (match.IsSafeFromStorm(match.GetUnit(near[0]).Position, Cyan), match.IsSafeFromStorm(match.GetUnit(near[1]).Position, Orange)));
        TestPeoples.EndCycle(match);
        Assert.False(match.IsSafeFromStorm(match.GetUnit(near[0]).Position, Cyan));
    }

    [Fact]
    public void AnAttackOnTheirFriendsOrALawSendsTheEnvoyHome()
    {
        (Match match, EntityId people) = Begin();
        match.StageLiking(people, Orange, 3);
        (EntityId envoy, _) = Send(match, Cyan, people, _tools, 6);
        TestLongEvents.Run(match, 20f);
        TestDamage.Deal(match, match.Buildings.First(building => building.Side == Orange).Id, 5, by: Cyan);
        Assert.Null(TestPeoples.Seen(match, null).Envoy);

        Send(match, Cyan, people, _bread, 6);
        TestLongEvents.Run(match, 20f);
        Assert.NotNull(TestPeoples.Seen(match, null).Envoy);
        match.StageTechnologies(Orange, new DefinitionId("the_assembly"));
        EntityId table = match.AddBuilding(Orange, new DefinitionId("assembly_table"), new Vector3(20f, 0f, -12f));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Orange, MatchOrder.CallAssembly(Orange, table, new DefinitionId("no_envoys"))).Rejection);

        // Cyan alone would make it a tie, but the people vote with their friends.
        Assert.Equal([new PeopleVoteView(TestPeoples.Plain.Id, Orange)], TestDeals.Seen(match, Cyan).Assembly!.Peoples);
        TestMatches.Order(match, Cyan, MatchOrder.Vote(Cyan, false));
        TestLongEvents.Run(match, 2f);
        Assert.Null(TestPeoples.Seen(match, null).Envoy);
        Assert.Equal(OrderRejection.NoEnvoysNow, Send(match, Cyan, people, _tools, 6).Rejection);
        Assert.True(match.GetUnit(envoy).IsAlive);
    }

    private static (Match Match, EntityId People) Begin()
    {
        (Match match, EntityId people) = TestPeoples.Settle(TestPeoples.Plain);
        foreach (SideId side in new[] { Cyan, Orange })
        {
            match.StageTechnologies(side, new DefinitionId("envoys"));
            EntityId depot = TestLongEvents.Depot(match, side, TestPeoples.Home + new Vector3(side == Cyan ? -10f : 10f, 0f, 0f));
            match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(_tools, 20), new GoodAmount(_bread, 20)]);
        }

        return (match, people);
    }

    private static (EntityId Unit, OrderRejection Rejection) Send(Match match, SideId side, EntityId people, DefinitionId gift, int amount)
    {
        EntityId unit = TestLongEvents.Units(match, side, 1, TestPeoples.Home + new Vector3(side == Cyan ? -10f : 10f, 0f, 3f))[0];
        return (unit, TestMatches.Order(match, side, MatchOrder.SendEnvoy(side, unit, people, gift, amount)).Rejection);
    }

    private static OrderRejection Ask(Match match, EntityId people, FavourKind kind, SideId? against = null) => TestMatches.Order(match, Cyan, MatchOrder.AskFavour(Cyan, people, kind, against)).Rejection;
}
