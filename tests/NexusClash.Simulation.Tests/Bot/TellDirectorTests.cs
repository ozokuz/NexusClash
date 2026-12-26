using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>How many Tells a Bot finds.</summary>
public sealed class TellDirectorTests
{
    private static readonly DefinitionId _shortage = new("false_shortage");

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(500, 1, 7)]
    [InlineData(1000, 8, 8)]
    public void ABotFindsAsManyTellsAsItsCharacterSays(int perMille, int least, int most)
    {
        (Match match, MatchRunner runner) = TestBots.Start(character => character with { TellPerMille = perMille, MostSchemes = 0 }, bots: SideId.Cyan);
        for (int good = 0; good < 8; good++)
        {
            match.GiveScheme(SideId.Orange, _shortage);
            Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.PlaySchemeOnGood(SideId.Orange, _shortage, good)).Rejection);
        }

        runner.Run(44 * TickRate.TicksPerSecond);

        int found = match.SchemeHits.Count(hit => hit.IsExposed);
        Assert.InRange(found, least, most);
    }
}
