using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// Whole matches between Bots with Combhold in them. Every one must finish, and against each other Faction
/// they win some and lose some; the test output lists who won, for the win rates. In the Soak category.
/// </summary>
[Trait("Category", "Soak")]
public sealed class CombholdBotMatchTests
{
    [Fact]
    public void TheyBeatClankersAndLoseToThem() => BeatAndLoseTo(TestFactions.Clankers);

    [Fact]
    public void TheyBeatElaransAndLoseToThem() => BeatAndLoseTo(ShippedElarans.Id);

    [Fact]
    public void MirrorMatchesAndMatchesWithEveryOtherFactionFinish()
    {
        DefinitionId[] mirror = [ShippedCombhold.Id, ShippedCombhold.Id];
        DefinitionId[] three = [ShippedCombhold.Id, TestFactions.Clankers, ShippedElarans.Id];
        (int Seed, MatchFormat Format, DefinitionId[] Factions)[] runs =
        [
            .. BotDuels.Seeds.Take(4).Select(seed => (seed, MatchFormat.OneVsOne, mirror)),
            .. BotDuels.Seeds.Take(3).Select(seed => (seed, MatchFormat.FreeForAllThree, three)),
            (BotDuels.Seeds[0], MatchFormat.OneVsOne, [ShippedCombhold.Id, ShippedGorrakai.Id]),
            (BotDuels.Seeds[0], MatchFormat.OneVsOne, [ShippedSnaggletooths.Id, ShippedCombhold.Id]),
        ];

        BotDuels.Played[] played = ParallelWork.Run(runs, run => BotDuels.Play(run.Seed, run.Format, run.Factions));

        BotDuels.Report(TestContext.Current.TestOutputHelper, played, ShippedCombhold.Id);
        Assert.All(played, match => Assert.True(match.Winner != null, $"No winner: {match.State}."));
    }

    private static void BeatAndLoseTo(DefinitionId opponent)
    {
        BotDuels.Played[] played = BotDuels.BothSeats(ShippedCombhold.Id, opponent);

        BotDuels.Report(TestContext.Current.TestOutputHelper, played, ShippedCombhold.Id);
        Assert.All(played, match => Assert.True(match.Winner != null, $"No winner: {match.State}."));
        Assert.Contains(played, match => match.Winner == ShippedCombhold.Id);
        Assert.Contains(played, match => match.Winner == opponent);
    }
}
