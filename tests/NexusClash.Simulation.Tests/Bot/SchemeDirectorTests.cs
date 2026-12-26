using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>When and where a Bot plays the Schemes it holds, and what it does about those of others.</summary>
public sealed class SchemeDirectorTests
{
    private static readonly DefinitionId _shortage = new("false_shortage");

    [Fact]
    public void ABotPlaysTheSchemeItHoldsWhereItIsWorthMost()
    {
        (Match match, MatchRunner runner) = TestBots.Start(character => character with { SchemeNervePerMille = 1000 }, bots: SideId.Cyan);
        match.GiveScheme(SideId.Cyan, _shortage);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(metal: 45));

        runner.Run(4 * TickRate.TicksPerSecond);

        Assert.Equal(ShippedGoods.Metal, Assert.Single(match.SchemeHits).Target.Good);
        Assert.Equal(SideId.Cyan, match.SchemeHits[0].Sender);
    }

    /// <summary>What an Inspector would find is better used before it comes, and otherwise the Bot would have waited for a better moment.</summary>
    [Fact]
    public void ABotPlaysWhatItHoldsBeforeTheInspectorComes()
    {
        DefinitionId books = new("leaked_books");
        (Match match, MatchRunner runner) = TestBots.Start(character => character with { SchemeNervePerMille = 100 }, bots: SideId.Cyan);
        match.GiveScheme(SideId.Cyan, books);
        runner.Run(20 * TickRate.TicksPerSecond);
        Assert.Contains(books, match.BackMarket!.PocketOf(SideId.Cyan).Select(held => held.Scheme));

        match.GiveScheme(SideId.Orange, new("inspector"));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.PlaySchemeOnSide(SideId.Orange, new("inspector"), SideId.Cyan)).Rejection);
        runner.Run(10 * TickRate.TicksPerSecond);

        Assert.Empty(match.BackMarket.PocketOf(SideId.Cyan));
    }

    /// <summary>With Shares of it that cheap, the rival who holds three would soon have six.</summary>
    [Fact]
    public void ABotOpensItsBooksToEndARumourThatHelpsABuyout()
    {
        (Match match, MatchRunner runner) = TestBots.Start(bots: SideId.Cyan);
        match.BooksOf(SideId.Orange)!.Receive(Credits.Of(100_000));
        for (int share = 0; share < 3; share++)
        {
            TestMatches.RunUntil(match, () => match.ShareWaitOf(SideId.Orange, SideId.Cyan) == 0, 60);
            Assert.Equal(OrderRejection.None, TestShares.Buy(match, SideId.Orange, SideId.Cyan));
        }

        Assert.Equal(OrderRejection.None, TestMarketSchemes.PlayOn(match, SideId.Orange, new("planted_rumour"), SideId.Cyan));
        runner.Run(8 * TickRate.TicksPerSecond);

        Assert.True(match.HasOpenBooks(SideId.Cyan));
    }

    /// <summary>Beside the HQ, or if it stayed, the rival could build it in. It sees the HQ all the same.</summary>
    [Fact]
    public void WhoLooksAtARivalsBaseStopsShortOfTheHqAndTurnsBackAtOnce()
    {
        (Match match, MatchRunner runner) = TestBots.Start(character => character with { SchemesFromSeconds = 0 }, bots: SideId.Cyan);
        Vector3 hq = match.Buildings.First(building => building.Side == SideId.Orange).Position;
        float nearest = float.PositiveInfinity;
        int halvesAtRest = 0;
        for (int half = 0; half < 120; half++)
        {
            runner.Run(TickRate.TicksPerSecond / 2);
            UnitState visitor = match.Units.Where(unit => unit.Side == SideId.Cyan).MinBy(unit => Vector3.Distance(unit.Position, hq))!;
            float away = Vector3.Distance(visitor.Position, hq);
            nearest = MathF.Min(nearest, away);
            halvesAtRest += away < 15f && !visitor.Mover.IsMoving ? 1 : 0;
        }

        Assert.InRange(halvesAtRest, 0, 2);

        Assert.InRange(nearest, 5f, match.Definitions.GetUnit(TestMatches.Worker).SightRange);
    }
}
