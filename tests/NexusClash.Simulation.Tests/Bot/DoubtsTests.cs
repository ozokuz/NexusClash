using NexusClash.Simulation.Bot.Business;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>For how long a Bot believes what a Scheme makes up.</summary>
public sealed class DoubtsTests
{
    /// <summary>A false price counts for a Bot until it has had the time to think about it, and not after that.</summary>
    [Fact]
    public void ABotPlansWithAFalsePriceUntilItDoubtsIt()
    {
        Match match = TestMarketSchemes.OnFlatGround();
        BusinessWorld desk = TestBots.DeskOf(match, SideId.Cyan);
        Doubts doubts = new(MatchRandom.ForBot(1, SideId.Cyan), desk.Outlook);
        int ore = desk.Outlook.IndexOf(ShippedGoods.Ore);
        double before = LookFor(1);
        Assert.Equal(OrderRejection.None, TestMarketSchemes.PlayOn(match, SideId.Orange, TestMarketSchemes.Dearer, ShippedGoods.Ore));

        double believed = LookFor(desk.Rules.DoubtLeastSeconds - 2);
        double doubted = LookFor(desk.Rules.DoubtMostSeconds);

        Assert.True(believed > before * 1.05d, $"{before} {believed}");
        Assert.True(doubted < before + ((believed - before) * 0.5d), $"{before} {believed} {doubted}");

        double LookFor(int seconds)
        {
            for (int half = 0; half < seconds * 2; half++)
            {
                TestMatches.RunTicks(match, TickRate.TicksPerSecond / 2);
                BusinessWorld next = TestBots.DeskOf(match, SideId.Cyan, desk.Outlook);
                desk.Outlook.Look();
                doubts.Tick(next);
            }

            return desk.Outlook.PriceAt(ore, 0d);
        }
    }
}
