using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// Whole matches between Bots of the shipped Factions, each seed in both Seat orders. They must all
/// finish; the test output lists who won, for the win rates. In the Soak category.
/// </summary>
[Trait("Category", "Soak")]
public sealed class ElaranBotMatchTests
{
    [Fact]
    public void EveryMatchBetweenElaransAndClankersFinishes()
    {
        BotDuels.Played[] played = BotDuels.BothSeats(ShippedElarans.Id, TestFactions.Clankers);

        BotDuels.Report(TestContext.Current.TestOutputHelper, played, ShippedElarans.Id);
        Assert.All(played, match => Assert.True(match.Winner != null, $"No winner: {match.State}."));
    }
}
