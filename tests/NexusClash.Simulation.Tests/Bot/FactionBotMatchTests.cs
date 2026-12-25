using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// Whole matches between Bots with <paramref name="faction"/> in them. Every one must finish, and against the Clankers and
/// the Elarans they win some and lose some; the test output lists who won, for the win rates. Each Faction has a class of
/// its own, so that xUnit plays them side by side, and puts it in the Soak category.
/// </summary>
/// <param name="faction">The Faction whose matches these are.</param>
/// <param name="singleMatches">The Factions in both Seats of further matches, each played on the first seed.</param>
public abstract class FactionBotMatchTests(DefinitionId faction, params (DefinitionId First, DefinitionId Second)[] singleMatches)
{
    [Fact]
    public void TheyBeatClankersAndLoseToThem() => BeatAndLoseTo(TestFactions.Clankers);

    [Fact]
    public void TheyBeatElaransAndLoseToThem() => BeatAndLoseTo(ShippedElarans.Id);

    [Fact]
    public void MirrorMatchesAndMatchesWithOtherFactionsFinish()
    {
        DefinitionId[] mirror = [faction, faction];
        DefinitionId[] three = [faction, TestFactions.Clankers, ShippedElarans.Id];
        (int Seed, MatchFormat Format, DefinitionId[] Factions)[] runs =
        [
            .. BotDuels.Seeds.Take(4).Select(seed => (seed, MatchFormat.OneVsOne, mirror)),
            .. BotDuels.Seeds.Take(3).Select(seed => (seed, MatchFormat.FreeForAllThree, three)),
            .. singleMatches.Select(match => (BotDuels.Seeds[0], MatchFormat.OneVsOne, new[] { match.First, match.Second })),
        ];

        AssertAllFinished(ParallelWork.Run(runs, run => BotDuels.Play(run.Seed, run.Format, run.Factions)));
    }

    private void BeatAndLoseTo(DefinitionId opponent)
    {
        BotDuels.Played[] played = BotDuels.BothSeats(faction, opponent);

        AssertAllFinished(played);
        Assert.Contains(played, match => match.Winner == faction);
        Assert.Contains(played, match => match.Winner == opponent);
    }

    private void AssertAllFinished(IReadOnlyList<BotDuels.Played> played)
    {
        BotDuels.Report(TestContext.Current.TestOutputHelper, played, faction);
        Assert.All(played, match => Assert.True(match.Winner != null, $"No winner: {match.State}."));
    }
}

[Trait("Category", "Soak")]
public sealed class BlackquillBotMatchTests() : FactionBotMatchTests(
    ShippedBlackquill.Id,
    (ShippedBlackquill.Id, ShippedGorrakai.Id),
    (ShippedSnaggletooths.Id, ShippedBlackquill.Id),
    (ShippedCinderhoard.Id, ShippedBlackquill.Id),
    (ShippedCombhold.Id, ShippedBlackquill.Id));

[Trait("Category", "Soak")]
public sealed class CinderhoardBotMatchTests() : FactionBotMatchTests(ShippedCinderhoard.Id);

[Trait("Category", "Soak")]
public sealed class CombholdBotMatchTests() : FactionBotMatchTests(
    ShippedCombhold.Id,
    (ShippedCombhold.Id, ShippedGorrakai.Id),
    (ShippedSnaggletooths.Id, ShippedCombhold.Id));

[Trait("Category", "Soak")]
public sealed class GorrakaiBotMatchTests() : FactionBotMatchTests(
    ShippedGorrakai.Id,
    (ShippedGorrakai.Id, ShippedSnaggletooths.Id),
    (ShippedSnaggletooths.Id, ShippedGorrakai.Id));

[Trait("Category", "Soak")]
public sealed class SnaggletoothBotMatchTests() : FactionBotMatchTests(ShippedSnaggletooths.Id);
