using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// The default suite's short whole-match check, beside the Soak marathons (<see cref="BotVsBotTests"/>):
/// Bot-only matches from the very start, played in parallel in one process, have every Bot build and
/// give the same state hash every second when played twice from their seed.
/// </summary>
public sealed class BotVsBotSmokeTests
{
    private sealed record Run(int Seed, MatchFormat Format, int Seconds, int Copy);

    private sealed record Played(StateHashLog Hashes, int[] BuildingsPerSide);

    [Fact]
    public void ShortBotMatchesPlayedInParallelGiveTheSameHashesTwice()
    {
        Run[] matches =
        [
            new(4242, MatchFormat.OneVsOne, 90, 0),
            new(12, MatchFormat.TwoVsTwo, 45, 0),
        ];
        Run[] runs = [.. matches, .. matches.Select(m => m with { Copy = 1 })];

        Played[] played = ParallelWork.Run(runs, Play);

        for (int i = 0; i < matches.Length; i++)
        {
            Played first = played[i];
            Played second = played[i + matches.Length];
            Assert.Equal(matches[i].Seconds, first.Hashes.Entries.Count);
            Assert.Null(first.Hashes.FirstDifferenceFrom(second.Hashes));
            Assert.Equal(first.Hashes.Entries.Count, second.Hashes.Entries.Count);
            Assert.All(first.BuildingsPerSide, buildings => Assert.True(buildings > 1, $"{matches[i]}: a Bot built nothing."));
        }
    }

    private static Played Play(Run run)
    {
        MatchRunner runner = BotMatches.Create(run.Seed, run.Format, ownGround: true);
        StateHashLog hashes = new();
        for (int tick = 0; tick < run.Seconds * TickRate.TicksPerSecond; tick++)
        {
            runner.Step();
            hashes.RecordIfDue(runner.Match);
        }

        int[] buildings = [.. MatchFormats.Sides(run.Format).Select(side => runner.Match.Buildings.Count(b => b.Side == side && b.IsAlive))];
        return new Played(hashes, buildings);
    }
}
