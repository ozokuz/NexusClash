using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>Whole mirror matches between Bots of every shipped Faction in every Environment but the first, which the Factions' own tests play. In the Soak category.</summary>
[Trait("Category", "Soak")]
public sealed class EnvironmentBotMatchTests
{
    private const int SeedCount = 4;

    public static TheoryData<string> Factions => [.. ShippedDefinitions.Factions().Select(shipped => shipped.Faction.Id.Value)];

    [Theory]
    [MemberData(nameof(Factions))]
    public void MirrorMatchesFinishInEveryOtherEnvironment(string faction)
    {
        DefinitionId id = new(faction);
        (int Seed, DefinitionId Environment)[] runs =
        [
            .. ShippedDefinitions.Create().Environments.Skip(1).SelectMany(world => BotDuels.Seeds.Take(SeedCount).Select(seed => (seed, world.Id))),
        ];

        BotDuels.Played[] played = ParallelWork.Run(runs, run => BotDuels.Play(run.Seed, MatchFormat.OneVsOne, [id, id], run.Environment));

        BotDuels.Report(TestContext.Current.TestOutputHelper, played, id);
        Assert.All(played, match => Assert.True(match.Winner != null, $"No winner: {match.State}."));
    }
}
