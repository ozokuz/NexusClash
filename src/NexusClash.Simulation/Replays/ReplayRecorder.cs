using System;
using System.Collections.Generic;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Replays;

/// <summary>
/// Records a match as it is played (ADR 0009): every order the match applies, with its tick and
/// phase, and the state hash every <see cref="StateHashLog.IntervalTicks"/> ticks. Call
/// <see cref="AfterTick"/> once every tick completes; <see cref="Finish"/> makes the Replay.
/// </summary>
public sealed class ReplayRecorder : IDisposable
{
    private readonly Match _match;
    private readonly List<AppliedOrder> _orders = new();
    private readonly StateHashLog _hashes;

    public ReplayRecorder(Match match, int hashIntervalTicks = StateHashLog.DefaultIntervalTicks)
    {
        ArgumentNullException.ThrowIfNull(match);
        _match = match;
        _hashes = new StateHashLog(hashIntervalTicks);
        _match.OrderApplied += OnOrderApplied;
    }

    public IReadOnlyList<AppliedOrder> Orders => _orders;

    public StateHashLog Hashes => _hashes;

    /// <summary>Records the state hash when the tick just completed is due one.</summary>
    public void AfterTick() => _hashes.RecordIfDue(_match);

    /// <summary>Records the hash of the state after the final tick, unless the log has it already.</summary>
    public void RecordFinalHash()
    {
        if (!_hashes.Has(_match.Tick))
        {
            _hashes.Record(_match.Tick, _match.ComputeStateHash());
        }
    }

    /// <summary>The Replay recorded so far, under <paramref name="header"/>.</summary>
    public Replay Finish(ReplayHeader header) => new(header, [.. _orders], _hashes.IntervalTicks, [.. _hashes.Entries]);

    /// <summary>Stops recording orders.</summary>
    public void Dispose() => _match.OrderApplied -= OnOrderApplied;

    private void OnOrderApplied(AppliedOrder order) => _orders.Add(order);
}
