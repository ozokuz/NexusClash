using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// Whole matches between Bots end: no economy runs dry and no last building is left standing where nobody goes. Every shipped Faction plays itself, where both
/// are as slow, and somebody else; the worlds and Formats come in turn. Who wins how often is asked of <c>tools/balance.py</c>, which plays many more. In the Soak category.
/// </summary>
[Trait("Category", "Soak")]
public sealed class WholeBotMatchTests
{
    [Fact]
    public void EveryFactionsMatchesEnd()
    {
        DefinitionId[] factions = [.. ShippedDefinitions.Factions().Select(shipped => shipped.Faction.Id)];
        DefinitionId[] worlds = [.. ShippedDefinitions.Create().Environments.Select(world => world.Id)];
        (MatchFormat Format, DefinitionId[] Factions, DefinitionId World, int Seed)[] runs =
        [
            .. factions.Select((faction, i) => (MatchFormat.OneVsOne, new[] { faction, faction }, worlds[i % worlds.Length], BotDuels.Seeds[i % 4])),
            .. factions.Select((faction, i) => (MatchFormat.OneVsOne, new[] { factions[(i + 1) % factions.Length], faction }, worlds[0], BotDuels.Seeds[i % BotDuels.Seeds.Count])),
            (MatchFormat.FreeForAllThree, [ShippedCombhold.Id, TestFactions.Clankers, ShippedElarans.Id], worlds[0], BotDuels.Seeds[0]),
            (MatchFormat.TwoVsTwo, [ShippedGorrakai.Id, TestFactions.Clankers, ShippedBlackquill.Id, ShippedElarans.Id], worlds[0], BotDuels.Seeds[1]),
        ];

        BotDuels.Played[] played = ParallelWork.Run(runs, run => BotDuels.Play(run.Seed, run.Format, run.Factions, run.World));

        Array.ForEach(played, match => TestContext.Current.TestOutputHelper?.WriteLine(match.State));
        Assert.All(played, match => Assert.True(match.Winner != null, $"No winner: {match.State}."));
    }
}
