using System;
using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Replays;

/// <summary>One recorded state hash: the match's state hash after <see cref="Tick"/> ticks.</summary>
public readonly record struct StateHashEntry(long Tick, ulong Hash);

/// <summary>
/// The state hash of a match every <see cref="IntervalTicks"/> ticks (ADR 0009). A Replay records
/// one while the match is played and compares it with one taken on playback; determinism tests
/// compare two runs of the same match the same way.
/// </summary>
public sealed class StateHashLog
{
    /// <summary>One hash per simulated second.</summary>
    public const int DefaultIntervalTicks = TickRate.TicksPerSecond;

    private readonly List<StateHashEntry> _entries = new();

    public StateHashLog(int intervalTicks = DefaultIntervalTicks)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(intervalTicks, 1);
        IntervalTicks = intervalTicks;
    }

    public int IntervalTicks { get; }

    public IReadOnlyList<StateHashEntry> Entries => _entries;

    /// <summary>True when the log holds the state after <paramref name="tick"/> already.</summary>
    public bool Has(long tick) => _entries.Count > 0 && _entries[^1].Tick == tick;

    /// <summary>Records <paramref name="hash"/> as the state after <paramref name="tick"/>.</summary>
    public void Record(long tick, ulong hash) => _entries.Add(new StateHashEntry(tick, hash));

    /// <summary>Records <paramref name="match"/>'s hash when its tick count is a multiple of the interval; call after every tick.</summary>
    public void RecordIfDue(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);
        if (match.Tick % IntervalTicks == 0 && !Has(match.Tick))
        {
            Record(match.Tick, match.ComputeStateHash());
        }
    }

    /// <summary>
    /// The first entry where this log and <paramref name="other"/> disagree, comparing as far as
    /// both reach, or null when they agree throughout.
    /// </summary>
    public StateHashEntry? FirstDifferenceFrom(StateHashLog other)
    {
        ArgumentNullException.ThrowIfNull(other);
        int count = SimMath.Min(_entries.Count, other._entries.Count);
        for (int i = 0; i < count; i++)
        {
            if (_entries[i] != other._entries[i])
            {
                return _entries[i];
            }
        }

        return null;
    }
}
