using System.Linq;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What a Bot does about a shock that is coming.</summary>
public sealed class ShockDirectorTests
{
    /// <summary>Its Wood stands still in the rain unless it is covered, and by then the Bot lives on Wood.</summary>
    [Fact]
    public void ABotCoversWhatAShockWouldStop()
    {
        (Match match, MatchRunner runner) = TestBots.Start(economy: economy => economy with { Shocks = economy.Shocks! with { HardPerMille = 1000, Times = economy.Shocks.Times with { FirstAtSeconds = 180, NoticeSeconds = 60 } } }, bots: SideId.Cyan);

        while (match.Shock == null)
        {
            runner.Step();
        }

        CardInPlay cover = match.CardsInPlay.First(card => card.Card == match.Mode.Economy!.Shocks!.Cover.Id);
        Assert.Equal(SideId.Cyan, match.GetBuilding(cover.Target.Building).Side);
    }
}
