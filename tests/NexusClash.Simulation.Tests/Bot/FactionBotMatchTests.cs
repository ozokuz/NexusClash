using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// Whole matches between Bots with a Faction in them that came after Clankers and Elarans. Every one must finish, and
/// against each of those two they win some and lose some; the test output lists who won, for the win rates. In the Soak
/// category.
/// </summary>
[Trait("Category", "Soak")]
public sealed class FactionBotMatchTests
{
    private static readonly DefinitionId[] _newFactions =
        [ShippedBlackquill.Id, ShippedCinderhoard.Id, ShippedCombhold.Id, ShippedGorrakai.Id, ShippedSnaggletooths.Id];

    /// <summary>The Factions in both Seats of the single matches between two of the new ones, under the Faction that reports them.</summary>
    private static readonly (DefinitionId Of, DefinitionId First, DefinitionId Second)[] _singleMatches =
    [
        (ShippedBlackquill.Id, ShippedBlackquill.Id, ShippedGorrakai.Id),
        (ShippedBlackquill.Id, ShippedSnaggletooths.Id, ShippedBlackquill.Id),
        (ShippedBlackquill.Id, ShippedCinderhoard.Id, ShippedBlackquill.Id),
        (ShippedBlackquill.Id, ShippedCombhold.Id, ShippedBlackquill.Id),
        (ShippedCombhold.Id, ShippedCombhold.Id, ShippedGorrakai.Id),
        (ShippedCombhold.Id, ShippedSnaggletooths.Id, ShippedCombhold.Id),
        (ShippedGorrakai.Id, ShippedGorrakai.Id, ShippedSnaggletooths.Id),
        (ShippedGorrakai.Id, ShippedSnaggletooths.Id, ShippedGorrakai.Id),
    ];

    public static TheoryData<string> Factions => [.. _newFactions.Select(faction => faction.Value)];

    public static TheoryData<string, string> Duels
    {
        get
        {
            TheoryData<string, string> duels = [];
            foreach (DefinitionId faction in _newFactions)
            {
                duels.Add(faction.Value, TestFactions.Clankers.Value);
                duels.Add(faction.Value, ShippedElarans.Id.Value);
            }

            return duels;
        }
    }

    [Theory]
    [MemberData(nameof(Duels))]
    public void TheyBeatTheOpponentAndLoseToThem(string faction, string opponent)
    {
        DefinitionId us = new(faction);
        DefinitionId them = new(opponent);

        BotDuels.Played[] played = BotDuels.BothSeats(us, them);

        AssertAllFinished(played, us);
        Assert.Contains(played, match => match.Winner == us);
        Assert.Contains(played, match => match.Winner == them);
    }

    [Theory]
    [MemberData(nameof(Factions))]
    public void MirrorMatchesAndMatchesWithOtherFactionsFinish(string faction)
    {
        DefinitionId us = new(faction);
        DefinitionId[] mirror = [us, us];
        DefinitionId[] three = [us, TestFactions.Clankers, ShippedElarans.Id];
        (int Seed, MatchFormat Format, DefinitionId[] Factions)[] runs =
        [
            .. BotDuels.Seeds.Take(4).Select(seed => (seed, MatchFormat.OneVsOne, mirror)),
            .. BotDuels.Seeds.Take(3).Select(seed => (seed, MatchFormat.FreeForAllThree, three)),
            .. _singleMatches.Where(match => match.Of == us)
                .Select(match => (BotDuels.Seeds[0], MatchFormat.OneVsOne, new[] { match.First, match.Second })),
        ];

        AssertAllFinished(ParallelWork.Run(runs, run => BotDuels.Play(run.Seed, run.Format, run.Factions)), us);
    }

    private static void AssertAllFinished(IReadOnlyList<BotDuels.Played> played, DefinitionId faction)
    {
        BotDuels.Report(TestContext.Current.TestOutputHelper, played, faction);
        Assert.All(played, match => Assert.True(match.Winner != null, $"No winner: {match.State}."));
    }
}
