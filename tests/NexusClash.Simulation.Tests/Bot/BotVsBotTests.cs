using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// Bots play whole matches through the runner, several at once in one process (the library holds no
/// static state), and each match played twice from its seed gives the same state hash every second.
/// Eight matches of minutes each, in the Soak category: the default suite plays
/// <see cref="BotVsBotSmokeTests"/> instead.
/// </summary>
[Trait("Category", "Soak")]
public sealed class BotVsBotTests
{
    private const int OneVsOneSeconds = 330;
    private const int FreeForAllSeconds = 150;

    private sealed record Run(int Seed, MatchFormat Format, int Seconds, int Copy);

    private sealed record Played(StateHashLog Hashes, int Launches, int Robots, bool Ended);

    [Fact]
    public void BotMatchesPlayedInParallelGiveTheSameHashesTwice()
    {
        Run[] matches =
        [
            new(4242, MatchFormat.OneVsOne, OneVsOneSeconds, 0),
            new(7, MatchFormat.OneVsOne, OneVsOneSeconds, 0),
            new(31, MatchFormat.FreeForAllFour, FreeForAllSeconds, 0),
            new(12, MatchFormat.TwoVsTwo, FreeForAllSeconds, 0),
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
            Assert.True(first.Robots > MatchFormats.SideCount(matches[i].Format) * 4, $"{matches[i]}: the Bots built no Robots.");
        }

        // In 1v1 the Bots launch attack waves within the first five and a half minutes.
        Assert.True(played[0].Launches > 0);
        Assert.True(played[1].Launches > 0);
    }

    private static Played Play(Run run)
    {
        MatchRunner runner = BotMatches.Create(run.Seed, run.Format);
        StateHashLog hashes = new();
        for (int tick = 0; tick < run.Seconds * TickRate.TicksPerSecond; tick++)
        {
            runner.Step();
            hashes.RecordIfDue(runner.Match);
        }

        int launches = runner.Sources.OfType<MatchBot>().Sum(bot => bot.LaunchCount);
        int robots = runner.Match.Robots.Count(robot => robot.IsAlive);
        return new Played(hashes, launches, robots, runner.Match.Outcome.IsOver);
    }
}
