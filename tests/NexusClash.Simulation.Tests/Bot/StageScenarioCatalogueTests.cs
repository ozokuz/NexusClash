using System.Linq;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// Every stage in the <see cref="StageScenarios.All"/> catalogue, the scenarios a profiler plays,
/// builds and plays, and played twice, or from a keyframe of its staging restored into a fresh match,
/// it ends on the same state hash. The stage tests play the stages further; here each plays its first
/// <see cref="PlaySeconds"/>.
/// </summary>
public sealed class StageScenarioCatalogueTests
{
    private const float PlaySeconds = 10f;

    [Fact]
    public void TheCatalogueNamesEveryStageOnce()
    {
        Assert.Equal(
            ["EarlyEconomy", "BaseExpansion", "MidGameCombat", "LateGameAssault", "LargeLongMatch", "BotDecisions", "SmallCartColony", "JammedCartColony", "Town", "LargeResearchMatch"],
            StageScenarios.All.Select(stage => stage.Name));
    }

    [Fact]
    public void EveryStagePlaysTheSameTwiceAndFromAKeyframeOfItsStaging()
    {
        StageScenario[] runs = [.. StageScenarios.All, .. StageScenarios.All];
        bool[] restored = [.. StageScenarios.All.Select(_ => false), .. StageScenarios.All.Select(_ => true)];

        (string Name, long Tick, ulong Hash)[] played = ParallelWork.Run([.. runs.Zip(restored)], run =>
        {
            (StageScenario stage, bool fromKeyframe) = run;
            StagedMatch staged = stage.Declare().Build();
            if (fromKeyframe)
            {
                ulong stagedHash = staged.Match.ComputeStateHash();
                staged = staged.RestoredTwin();
                Assert.Equal(stagedHash, staged.Match.ComputeStateHash());
            }

            staged.RunFor(PlaySeconds);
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
