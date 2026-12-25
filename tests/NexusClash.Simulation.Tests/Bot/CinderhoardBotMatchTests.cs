using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// Whole matches between Bots with the Cinderhoard in them. Every one must finish, and against each other Faction
/// they win some and lose some; the test output lists who won, for the win rates. In the Soak category.
/// </summary>
[Trait("Category", "Soak")]
public sealed class CinderhoardBotMatchTests
{
    [Fact]
    public void TheyBeatClankersAndLoseToThem() => BeatAndLoseTo(TestFactions.Clankers);

    [Fact]
    public void TheyBeatElaransAndLoseToThem() => BeatAndLoseTo(ShippedElarans.Id);

    [Fact]
    public void MirrorMatchesAndMatchesWithEveryOtherFactionFinish()
    {
        DefinitionId[] mirror = [ShippedCinderhoard.Id, ShippedCinderhoard.Id];
        DefinitionId[] three = [ShippedCinderhoard.Id, TestFactions.Clankers, ShippedElarans.Id];
        (int Seed, MatchFormat Format, DefinitionId[] Factions)[] runs =
        [
            .. BotDuels.Seeds.Take(4).Select(seed => (seed, MatchFormat.OneVsOne, mirror)),
            .. BotDuels.Seeds.Take(3).Select(seed => (seed, MatchFormat.FreeForAllThree, three)),
        ];

        BotDuels.Played[] played = ParallelWork.Run(runs, run => BotDuels.Play(run.Seed, run.Format, run.Factions));

        BotDuels.Report(TestContext.Current.TestOutputHelper, played, ShippedCinderhoard.Id);
        Assert.All(played, match => Assert.True(match.Winner != null, $"No winner: {match.State}."));
    }

    private static void BeatAndLoseTo(DefinitionId opponent)
    {
        BotDuels.Played[] played = BotDuels.BothSeats(ShippedCinderhoard.Id, opponent);

        BotDuels.Report(TestContext.Current.TestOutputHelper, played, ShippedCinderhoard.Id);
        Assert.All(played, match => Assert.True(match.Winner != null, $"No winner: {match.State}."));
        Assert.Contains(played, match => match.Winner == ShippedCinderhoard.Id);
        Assert.Contains(played, match => match.Winner == opponent);
    }
}
