using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NexusClash.Simulation.Tests.Shared.Scenarios;

namespace NexusClash.Simulation.Tests.Shared.Traces;

/// <summary>One traced thing at one tick, such as Robot 12: its kind, its id among that kind, and what was observed.</summary>
internal readonly record struct TraceEntry(string Kind, string Id, string Value);

/// <summary>Everything traced at one tick, entries of a kind together.</summary>
internal sealed record TraceSample(long Tick, IReadOnlyList<TraceEntry> Entries);

/// <summary>
/// What happened in a match, sampled at a fixed interval of match time and written as text that owes
/// nothing to how the simulation stores or serializes its state (<see cref="MatchTraceReader"/> does
/// all the reading). Two traces are equal exactly when play was the same at every sample: floats are
/// written in full, never rounded. The text has a <c>tick</c> line per sample, then a line per kind
/// of entry: <c>robot 12=worker cyan hp=80 at=1.5,0,2; 13=...</c>.
/// </summary>
internal sealed record MatchTrace(IReadOnlyList<TraceSample> Samples)
{
    /// <summary>Match time between two samples: five seconds.</summary>
    public const int IntervalTicks = 5 * TickRate.TicksPerSecond;

    private const string TickPrefix = "tick ";
    private const string EntrySeparator = "; ";

    /// <summary>
    /// Plays <paramref name="staged"/> until it ends or <paramref name="seconds"/> pass, sampling it
    /// before the first tick, every <see cref="IntervalTicks"/> and after the last tick; <paramref name="onTick"/> runs after every tick.
    /// </summary>
    public static MatchTrace Record(StagedMatch staged, float seconds, Action? onTick = null)
    {
        List<TraceSample> samples = [MatchTraceReader.Sample(staged.Match)];
        staged.RunFor(seconds, _ =>
        {
            onTick?.Invoke();
            if (staged.Match.Tick % IntervalTicks == 0)
            {
                samples.Add(MatchTraceReader.Sample(staged.Match));
            }
        });
        if (samples[^1].Tick != staged.Match.Tick)
        {
            samples.Add(MatchTraceReader.Sample(staged.Match));
        }

        return new MatchTrace(samples);
    }

    public string Format()
    {
        List<string> lines = [];
        foreach (TraceSample sample in Samples)
        {
            lines.Add($"{TickPrefix}{sample.Tick}");
            foreach (IGrouping<string, TraceEntry> kind in sample.Entries.GroupBy(entry => entry.Kind))
            {
                lines.Add($"{kind.Key} {string.Join(EntrySeparator, kind.Select(entry => $"{entry.Id}={entry.Value}"))}");
            }
        }

        return string.Join('\n', lines) + "\n";
    }

    public static MatchTrace Parse(string text)
    {
        List<TraceSample> samples = [];
        List<TraceEntry> entries = [];
        using StringReader reader = new(text);
        while (reader.ReadLine() is string line)
        {
            if (line.StartsWith(TickPrefix, StringComparison.Ordinal))
            {
                entries = [];
                samples.Add(new TraceSample(long.Parse(line[TickPrefix.Length..], System.Globalization.CultureInfo.InvariantCulture), entries));
                continue;
            }

            int kindEnd = line.IndexOf(' ', StringComparison.Ordinal);
            foreach (string entry in line[(kindEnd + 1)..].Split(EntrySeparator))
            {
                int idEnd = entry.IndexOf('=', StringComparison.Ordinal);
                entries.Add(new TraceEntry(line[..kindEnd], entry[..idEnd], entry[(idEnd + 1)..]));
            }
        }

        return new MatchTrace(samples);
    }

    /// <summary>
    /// Where <paramref name="actual"/> first leaves this baseline, naming <paramref name="scenario"/>,
    /// the tick and the first entity that differs; null when the traces are the same.
    /// </summary>
    public string? DescribeDifference(MatchTrace actual, string scenario)
    {
        for (int i = 0; i < Math.Max(Samples.Count, actual.Samples.Count); i++)
        {
            long? expectedTick = i < Samples.Count ? Samples[i].Tick : null;
            long? actualTick = i < actual.Samples.Count ? actual.Samples[i].Tick : null;
            if (expectedTick != actualTick)
            {
                return $"Match trace \"{scenario}\" differs from its baseline in length: "
                    + $"sample {i} is at {Describe(expectedTick)} in the baseline and {Describe(actualTick)} now.";
            }

            if (DescribeDifference(Samples[i], actual.Samples[i]) is string difference)
            {
                return $"Match trace \"{scenario}\" differs from its baseline at tick {expectedTick}: {difference}";
            }
        }

        return null;
    }

    private static string? DescribeDifference(TraceSample expected, TraceSample actual)
    {
        var before = expected.Entries.ToDictionary(entry => (entry.Kind, entry.Id), entry => entry.Value);
        var now = actual.Entries.ToDictionary(entry => (entry.Kind, entry.Id), entry => entry.Value);
        List<(string Kind, string Id)> differing =
        [
            .. before.Keys.Concat(now.Keys.Where(key => !before.ContainsKey(key)))
                .Where(key => before.GetValueOrDefault(key) != now.GetValueOrDefault(key)),
        ];
        if (differing.Count == 0)
        {
            return null;
        }

        (string Kind, string Id) first = differing[0];
        return $"{first.Kind} {first.Id} ({differing.Count} differ in all)\n"
            + $"  baseline: {before.GetValueOrDefault(first) ?? "not in the match"}\n"
            + $"  now:      {now.GetValueOrDefault(first) ?? "not in the match"}";
    }

    private static string Describe(long? tick) => tick is long value ? $"tick {value}" : "no tick";
}
