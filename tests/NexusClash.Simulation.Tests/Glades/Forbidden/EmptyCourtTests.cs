using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Forbidden;

/// <summary>The Empty Court: it remembers what Sides do to each other, and it can forbid that.</summary>
public sealed class EmptyCourtTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>Orange destroyed a building before anybody opened the court, which nobody can tell while it is closed. It pays what that was made of, once, and only as far as it has it. A Cover that was burned down takes nothing of that.</summary>
    [Fact]
    public void WhoeverDidHarmPaysItBack()
    {
        Match match = TestPerils.Closed("empty_court");
        EntityId camp = Ruin(match);
        Assert.Empty(TestDeals.Seen(match, Cyan).Glades!.Cases);
        GoodAmount cost = match.Definitions.GetBuilding(TestGlades.Camp).Cost[0];
        EntityId hq = match.Buildings.First(building => building.Side == Orange).Id;
        match.StageGoods(hq, StoreRole.Depot, [cost with { Amount = cost.Amount + 5 }]);
        int before = match.Goods.Available(Orange, GoodsContext.SideWide, cost.Good);
        int paid = match.Goods.Available(Cyan, GoodsContext.SideWide, cost.Good);

        match.Glades[0].KeepsPerMille = 500;
        TestGlades.Answer(match, new("case"));

        Assert.Equal(paid + cost.Amount, match.Goods.Available(Cyan, GoodsContext.SideWide, cost.Good));
        Assert.DoesNotContain(match.Buildings, building => building.Id == camp);
        Assert.Equal(before - cost.Amount, match.Goods.Available(Orange, GoodsContext.SideWide, cost.Good));
        Assert.Equal(OrderRejection.NobodyToSue, TestGlades.Seen(match, Cyan).Content!.Choices[0].Blocked);
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void NobodyCanSueForWhatWasConfessed()
    {
        Match match = TestPerils.Opened("empty_court");
        Ruin(match);
        Assert.Contains(TestDeals.Seen(match, Cyan).Glades!.Cases, found => found.By == Orange);
        Assert.Empty(TestDeals.Seen(match, Orange).Glades!.Cases);
        Assert.Equal(OrderRejection.None, TestGlades.Seen(match, Cyan).Content!.Choices[0].Blocked);
        EntityId camp = TestGlades.AddCamp(match, Orange);
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Orange, camp, new("confess")));
        TestGlades.Crew(match, Orange, camp, [match.SpawnUnit(Orange, TestColonies.WorkerOf(match), TestGlades.Middle + new Vector3(4f, 0f, 0f))]);
        TestPerils.WaitForAnswer(match, "confess", 60f);
        Assert.Equal(OrderRejection.NobodyToSue, TestGlades.Seen(match, Cyan).Content!.Choices[0].Blocked);
    }

    /// <summary>One of the crew stays for good. Then nobody hurts anybody for a minute, and it can't be done again in the same cycle.</summary>
    [Fact]
    public void WhoeverSitsInTheChairStopsAllAttacks()
    {
        Match match = TestPerils.Closed("empty_court");
        Assert.Equal(OrderRejection.NobodyInTheChair, CallTruce(match));
        TestGlades.Answer(match, new("sit"));
        UnitState victim = match.GetUnit(match.SpawnUnit(Cyan, TestPerils.Guard, TestGlades.Middle + new Vector3(-12f, 0f, 8f)));
        EntityId attacker = match.SpawnUnit(Orange, TestPerils.Guard, victim.Position + new Vector3(1f, 0f, 0f));
        Assert.Equal(OrderRejection.None, CallTruce(match));
        Assert.True(TestMatches.Order(match, Orange, MatchOrder.ForUnits(MatchOrderKind.Attack, Orange, [attacker], victim.Id)).Succeeded);
        int hp = victim.Hp;
        TestMatches.RunTicks(match, 50 * TickRate.TicksPerSecond);
        Assert.Equal(hp, victim.Hp);
        Assert.Equal(OrderRejection.AlreadySet, CallTruce(match));
        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);
        Assert.True(!victim.IsAlive || victim.Hp < hp);
        Assert.Equal(OrderRejection.StillResting, CallTruce(match));
    }

    /// <summary>In Short Economy it is about Schemes: the sender pays what it paid for them and half as much again.</summary>
    [Fact]
    public void ASchemeIsPaidBackInCredits()
    {
        Match match = TestGlades.BeginShort(new("empty_court"));
        SchemeRecord scheme = match.Mode.Economy!.Schemes!.Catalogue.First(each => each.Card.Target == CardTargetKind.RivalSide);
        match.BackMarket!.PocketOf(Orange).Add(new HeldScheme(scheme.Card.Id, Credits.Of(100)));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Orange, MatchOrder.PlaySchemeOnSide(Orange, scheme.Card.Id, Cyan)).Rejection);
        long before = Lead(match);
        TestGlades.AnswerShort(match, Cyan, new("case"));
        Assert.Equal(before + (2 * 150), Lead(match));
    }

    /// <summary>How many Credits Cyan has more than Orange.</summary>
    private static long Lead(Match match) => (TestLand.CreditsOf(match, Cyan) - TestLand.CreditsOf(match, Orange)).Whole;

    private static OrderRejection CallTruce(Match match) => TestMatches.Order(match, Cyan, MatchOrder.CallTruce(Cyan)).Rejection;

    /// <summary>Fighters of Orange take down a Camp that Cyan built somewhere, and leave the match.</summary>
    private static EntityId Ruin(Match match)
    {
        Vector3 at = new(-14f, 0f, -14f);
        EntityId camp = match.AddBuilding(Cyan, TestGlades.Camp, at);
        EntityId[] raiders = [.. Enumerable.Range(0, 6).Select(i => match.SpawnUnit(Orange, TestPerils.Guard, at + new Vector3(3f, 0f, i - 3f)))];
        Assert.True(TestMatches.Order(match, Orange, MatchOrder.ForUnits(MatchOrderKind.Attack, Orange, raiders, camp)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Buildings.All(building => building.Id != camp), 120f), "The Camp still stands.");
        foreach (EntityId raider in raiders)
        {
            match.Submit(Orange, MatchOrder.DebugDestroy(Orange, raider));
        }

        TestMatches.RunTicks(match, 1);
        return camp;
    }
}
