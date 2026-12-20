using System.Linq;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// Every stage in the <see cref="StageScenarios.All"/> catalogue, the scenarios a profiler plays,
/// builds and plays, and played twice it ends on the same state hash. The stage tests play the
/// stages further; here each plays its first <see cref="PlaySeconds"/>.
/// </summary>
public sealed class StageScenarioCatalogueTests
{
    private const float PlaySeconds = 10f;

    [Fact]
    public void TheCatalogueNamesFiveStagesOnce()
    {
        Assert.Equal(
            ["EarlyEconomy", "BaseExpansion", "MidGameCombat", "LateGameAssault", "BotDecisions"],
            StageScenarios.All.Select(stage => stage.Name));
    }

    [Fact]
    public void EveryStagePlaysTheSameTwice()
    {
        StageScenario[] runs = [.. StageScenarios.All, .. StageScenarios.All];

        (string Name, long Tick, ulong Hash)[] played = ParallelWork.Run(runs, stage =>
        {
            StagedMatch staged = stage.Play(PlaySeconds);
            return (stage.Name, staged.Match.Tick, staged.Match.ComputeStateHash());
        });

        int count = StageScenarios.All.Count;
        for (int i = 0; i < count; i++)
        {
            Assert.True(played[i].Tick > 0, $"{played[i].Name} played no tick.");
            Assert.Equal(played[i], played[i + count]);
        }
    }
}
