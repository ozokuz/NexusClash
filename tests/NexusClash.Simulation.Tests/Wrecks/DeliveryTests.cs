using System;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Wrecks;

/// <summary>The shock that brings wrecks: everybody sees the rings, and each is sold before it lands.</summary>
public sealed class DeliveryTests
{
    private static readonly DefinitionId _economy = new("short_economy");

    /// <summary>The shipped world with its shock after a minute and a half instead of nine, and nothing else to sell before.</summary>
    private static Match Begin() => StandardMatches.Create(
        4242, MatchFormat.FreeForAllThree, [ShippedElarans.Id, ShippedElarans.Id, ShippedElarans.Id], environment: new("breaker_fields"), mode: _economy,
        change: whole => whole.With(modes: [.. whole.Modes.Select(mode => mode.Id == _economy ? mode with { Economy = mode.Economy! with
        {
            Shocks = mode.Economy.Shocks! with { Times = mode.Economy.Shocks.Times with { FirstAtSeconds = 90, NoticeSeconds = 15 } },
            Patents = mode.Economy.Patents! with { Lots = [new LotRecord(3000, LotKind.Patent)] },
        } } : mode)]));

    [Fact]
    public void EachIsSoldBeforeItLandsAndOnlyItsBuyerMayTakeIt()
    {
        Match match = Begin();
        Assert.True(Run(match, () => match.AuctionHouse!.Current != null, 120));
        ComingDeposit first = match.ComingForSale!;
        int count = match.ComingDeposits.Count;
        Assert.True(count >= 2);
        Assert.Equal((LotKind.ComingDeposit, match.FillOf(first.Kind).Id), (match.AuctionHouse!.Current!.Kind, match.AuctionHouse.Current.Patent!.Value));
        Assert.Equal(count, TestDeals.Seen(match, SideId.Lime).ComingDeposits.Count);

        TestPatents.Bid(match, SideId.Orange);
        DepositCame came = RunToLanding(match);

        Assert.Equal(first.Place.X, came.Position.X, 0.01f);
        Assert.Equal(SideId.Orange, match.TakerOf(match.GetDeposit(came.Deposit)));
        Assert.Equal(new BoughtDepositView(came.Deposit, SideId.Orange), Assert.Single(TestDeals.Seen(match, SideId.Cyan).BoughtDeposits));

        // Nobody bids for the next: it is everybody's.
        DepositCame other = RunToLanding(match);
        Assert.Null(match.TakerOf(match.GetDeposit(other.Deposit)));
        Assert.Equal(count - 2, match.ComingDeposits.Count);
    }

    private static DepositCame RunToLanding(Match match)
    {
        for (int i = 0; i < 120 * TickRate.TicksPerSecond; i++)
        {
            if (match.Step().Events.OfType<DepositCame>().FirstOrDefault() is DepositCame came)
            {
                return came;
            }
        }

        throw new InvalidOperationException("Nothing came down.");
    }

    private static bool Run(Match match, Func<bool> isDone, int seconds)
    {
        for (int i = 0; i < seconds * TickRate.TicksPerSecond && !isDone(); i++)
        {
            match.Step();
        }

        return isDone();
    }
}
