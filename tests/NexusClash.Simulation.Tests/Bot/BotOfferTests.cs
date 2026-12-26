using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>How a Bot answers an offer. Orange is a Bot here, with 100 Ore in its Depot.</summary>
public sealed class BotOfferTests
{
    [Theory]
    [InlineData(30, 10, 1, false, OfferEnd.Accepted)]
    [InlineData(10, 30, 1, false, OfferEnd.Refused)]
    [InlineData(100, 40, 4, false, OfferEnd.Refused)] // A good price, but nearly all it has.
    [InlineData(30, 10, 1, true, OfferEnd.Refused)]
    public void ABotSaysYesToWhatIsWorthMoreThanItGivesFromWhoeverDidNotRobIt(int wood, int ore, int times, bool hasRobbed, OfferEnd answer)
    {
        TestOffers trade = TestOffers.Begin();
        MatchRunner runner = new(trade.Match, [new MatchBot(SideId.Orange)], record: false);
        trade.Match.Dealings!.Of(SideId.Orange, SideId.Cyan).RobbedAt = hasRobbed ? trade.Match.Tick : -1;
        trade.Match.Submit(SideId.Cyan, MatchOrder.MakeOffer(SideId.Cyan, TestOffers.WoodForOre(wood, ore, times)));

        OfferEnded? ended = null;
        for (int i = 0; i < 5 * TickRate.TicksPerSecond && ended == null; i++)
        {
            ended = runner.Step().Events.OfType<OfferEnded>().FirstOrDefault();
        }

        Assert.Equal(answer, ended?.End);
    }
}
