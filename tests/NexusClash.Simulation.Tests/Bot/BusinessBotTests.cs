using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What Bots do with their land, their Debt and their Shares in Short Economy.</summary>
public sealed class BusinessBotTests
{
    private static readonly DefinitionId _mode = new("short_economy");
    private static readonly DefinitionId _shark = new("shark");
    private static readonly DefinitionId _miller = new("miller");

    /// <summary>A stake waits for a Worker or for Units to step aside, and after half a minute the Bot has had its chance.</summary>
    [Fact]
    public void EveryStakeIsSoonBuiltOnOrPulledOut()
    {
        MatchRunner runner = BotMatches.Create(5, mode: _mode, characters: [_miller, _shark]);
        Dictionary<EntityId, long> first = [];
        while (runner.Match.Tick < 4 * 60 * TickRate.TicksPerSecond)
        {
            runner.Step();
            foreach (StakeState stake in runner.Match.Stakes)
            {
                first.TryAdd(stake.Id, runner.Match.Tick);
                Assert.True(runner.Match.Tick - first[stake.Id] <= 30 * TickRate.TicksPerSecond, $"{stake.Side} has held {stake.Building} for half a minute at {runner.Match.Tick}.");
            }
        }

        Assert.NotEmpty(first);
    }

    [Fact]
    public void ABotAtItsDebtLimitSellsWhatItHas()
    {
        Match match = BotMatches.CreateMatch(5, mode: _mode);
        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan, character: _miller)], record: false);
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, [new GoodAmount(ShippedGoods.Ore, 40)]);
        match.BooksOf(SideId.Cyan)!.Owe(match.BooksOf(SideId.Cyan)!.Credits + match.DebtLimitOf(SideId.Cyan));

        runner.Run(3 * TickRate.TicksPerSecond);

        Assert.True(match.BooksOf(SideId.Cyan)!.Debt < match.DebtLimitOf(SideId.Cyan));
        Assert.InRange(match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Ore), 0, 5);
    }

    /// <summary>What the rival paid for its open Shares is enough to take one back before the time is up.</summary>
    [Fact]
    public void ABotStopsAFinalCallOnItself()
    {
        Match match = BotMatches.CreateMatch(5, MatchFormat.FreeForAllThree, mode: _mode);
        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan, character: _miller)], record: false);
        match.BooksOf(SideId.Orange)!.Receive(Credits.Of(100000));
        while (match.FinalCalls.Count == 0)
        {
            TestMatches.RunUntil(match, () => match.ShareWaitOf(SideId.Orange, SideId.Cyan) == 0, 60);
            Assert.Equal(OrderRejection.None, TestShares.Buy(match, SideId.Orange, SideId.Cyan));
        }


        while (match.FinalCalls.Count > 0)
        {
            runner.Step();
        }

        Assert.False(match.IsBranch(SideId.Cyan));
    }
}
