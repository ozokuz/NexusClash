using System;
using System.Collections.Generic;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Replays;

/// <summary>
/// Records a match as it is played (ADR 0009) from each tick's <see cref="TickResult"/>: every order
/// the match applied, with its tick and phase, the state hash every
/// <see cref="StateHashLog.IntervalTicks"/> ticks, and the hash after the tick the match ended in.
/// <see cref="Finish"/> makes the Replay.
/// </summary>
public sealed class ReplayRecorder
{
    private readonly Match _match;
    private readonly List<AppliedOrder> _orders = new();
    private readonly StateHashLog _hashes;

    public ReplayRecorder(Match match, int hashIntervalTicks = StateHashLog.DefaultIntervalTicks)
    {
        ArgumentNullException.ThrowIfNull(match);
        _match = match;
        _hashes = new StateHashLog(hashIntervalTicks);
    }

    public IReadOnlyList<AppliedOrder> Orders => _orders;

    public StateHashLog Hashes => _hashes;

    /// <summary>How many ticks the recording covers.</summary>
    public long LengthTicks => _match.Tick;

    /// <summary>Records the tick <paramref name="result"/> closed: its applied orders, and the state hash when due or when the match ended in it.</summary>
    public void Record(TickResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        _orders.AddRange(result.Applied);
        _hashes.RecordIfDue(_match);
        foreach (TickEvent tickEvent in result.Events)
        {
            if (tickEvent is MatchEnded)
            {
                RecordFinalHash();
            }
        }
    }

    /// <summary>Records the hash of the state now as the last one, unless the log has it already.</summary>
    public void RecordFinalHash()
    {
        if (!_hashes.Has(_match.Tick))
        {
            _hashes.Record(_match.Tick, _match.ComputeStateHash());
        }
    }

    /// <summary>The Replay recorded so far, under <paramref name="header"/>.</summary>
    public Replay Finish(ReplayHeader header) => new(header, [.. _orders], _hashes.IntervalTicks, [.. _hashes.Entries]);
}
