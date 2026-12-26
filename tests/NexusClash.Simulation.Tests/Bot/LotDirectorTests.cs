using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>Which lots a Bot bids for, and how much.</summary>
public sealed class LotDirectorTests
{
    /// <summary>However rich the rival, the Bot lets it have the lot once that costs more than it is worth, and until then it takes a while for every bid.</summary>
    [Fact]
    public void ABotBidsUpToWhatALotIsWorthToIt()
    {
        (Match match, MatchRunner runner) = TestBots.Start(economy: economy => WithOneLot(economy, "double_entry"), bots: SideId.Cyan);
        match.BooksOf(SideId.Orange)!.Receive(Credits.Of(100_000));
        match.BooksOf(SideId.Cyan)!.Receive(Credits.Of(20_000));
        while (match.AuctionHouse!.Current == null)
        {
            runner.Step();
        }

        int bids = 0;
        long topped = match.Tick;
        List<long> took = [];
        SideId? leader = null;
        while (match.AuctionHouse.Current is Auction auction)
        {
            if (auction.Leader == SideId.Cyan && leader != SideId.Cyan)
            {
                bids++;
                took.Add(match.Tick - topped);
                Assert.Equal(OrderRejection.None, TestPatents.Bid(match, SideId.Orange));
                topped = match.Tick;
            }

            leader = match.AuctionHouse.Current?.Leader;
            runner.Step();
        }

        Assert.InRange(bids, 1, 50);
        Assert.All(took, ticks => Assert.InRange(ticks, TickRate.TicksPerSecond, match.Mode.Economy!.Patents!.BidSeconds * TickRate.TicksPerSecond));
        Assert.Equal(SideId.Orange, Assert.Single(match.AuctionHouse.Patents).Owner);
    }

    /// <summary>A Bot never folds up a building, and the Clankers have no crews in their factories.</summary>
    [Theory]
    [InlineData("folding_walls")]
    [InlineData("self_winding_engine")]
    public void ABotLetsALotGoThatItHasNoUseFor(string patent)
    {
        (Match match, MatchRunner runner) = TestBots.Start(economy: economy => WithOneLot(economy, patent), bots: SideId.Cyan);

        runner.Run(120 * TickRate.TicksPerSecond);

        Assert.Empty(match.AuctionHouse!.Patents);
    }

    private static EconomyRecord WithOneLot(EconomyRecord economy, string patent) =>
        economy with { Patents = economy.Patents! with { Lots = [new LotRecord(60, LotKind.Patent)], Catalogue = [economy.Patents.Find(new(patent))!] } };
}
