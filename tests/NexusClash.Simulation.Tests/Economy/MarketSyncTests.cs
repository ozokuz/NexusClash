using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>The Market is one for everybody: the same on the Host, for a Guest and in the Replay. A Side's books are its own.</summary>
public sealed class MarketSyncTests
{
    private static readonly DefinitionId[] _traded = [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal];

    [Fact]
    public void PricesAreTheSameForHostGuestAndReplayAfterALongRunOfTrades()
    {
        Random random = new(147);
        Match host = Create();
        MatchRunner runner = new(host, []);
        List<MarketView> seen = [];
        for (int i = 0; i < 2000; i++)
        {
            SideId side = random.Next(2) == 0 ? SideId.Cyan : SideId.Orange;
            DefinitionId good = _traded[random.Next(_traded.Length)];
            int amount = random.Next(1, 12);
            runner.Step([new SubmittedOrder(side, random.Next(2) == 0 ? MatchOrder.BuyGood(side, good, amount) : MatchOrder.SellGood(side, good, amount), default)]);
            if (i % 100 == 0)
            {
                MatchView hosted = Observer.Observe(host, Viewer.Of(SideId.Cyan));
                MarketView guest = MatchSnapshot.Decode(MatchSnapshot.Encode(Observer.Observe(host, Viewer.Of(SideId.Orange)), [])).View.Market!;
                Assert.Equal(hosted.Market, guest);
                seen.Add(guest);
            }
        }

        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], host.Tick, false, null, MatchEndReason.None);
        ReplayPlayback playback = new(ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header))), Create());
        for (int i = 0; i < 2000; i++)
        {
            Assert.True(playback.Step());
            if (i % 100 == 0)
            {
                Assert.Equal(seen[i / 100], Observer.Observe(playback.Match, Viewer.Spectator).Market);
            }
        }

        Assert.False(playback.IsOutOfSync);
        Assert.True(new HashSet<MarketView>(seen).Count > 10, "The trades moved the prices.");
    }

    [Fact]
    public void OnlyTheSideItselfAndSpectatorsSeeItsBooks()
    {
        Match match = TestEconomy.OnFlatGround();
        TestEconomy.Buy(match, ShippedGoods.Wood, 5);

        MatchView own = Decoded(match, Viewer.Of(SideId.Cyan));
        MatchView rival = Decoded(match, Viewer.Of(SideId.Orange));
        MatchView spectator = Decoded(match, Viewer.Spectator);

        Assert.Equal(match.BooksOf(SideId.Cyan)!.Credits, BooksIn(own, SideId.Cyan)!.Credits);
        Assert.Null(BooksIn(rival, SideId.Cyan));
        Assert.NotNull(BooksIn(rival, SideId.Orange));
        Assert.Equal(BooksIn(own, SideId.Cyan), BooksIn(spectator, SideId.Cyan));
        Assert.NotNull(BooksIn(spectator, SideId.Orange));
    }

    private static MatchView Decoded(Match match, Viewer viewer) => MatchSnapshot.Decode(MatchSnapshot.Encode(Observer.Observe(match, viewer), [])).View;

    private static SideBooksView? BooksIn(MatchView view, SideId side)
    {
        foreach (SideView seen in view.Sides)
        {
            if (seen.Side == side)
            {
                return seen.Books;
            }
        }

        return null;
    }

    private static Match Create() => TestEconomy.OnFlatGround();
}
