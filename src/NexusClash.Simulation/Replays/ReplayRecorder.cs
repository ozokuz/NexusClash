using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Replays;

/// <summary>
/// Records a match as it is played (ADR 0009) from each tick's <see cref="TickResult"/>: every order
/// the match applied, with its tick and phase, the state hash every
/// <see cref="StateHashLog.IntervalTicks"/> ticks, the hash after the tick the match ended in, and a
/// <see cref="SimulationKeyframe"/> every <see cref="KeyframeIntervalTicks"/> for the file to persist
/// (compressed when it is written). <see cref="Finish"/> makes the Replay.
/// </summary>
public sealed class ReplayRecorder
{
    private readonly Match _match;
    private readonly List<AppliedOrder> _orders = new();
    private readonly StateHashLog _hashes;
    private readonly List<SimulationKeyframe> _keyframes = new();

    /// <summary>Match time between two persisted Keyframes: 60 s.</summary>
    public const int DefaultKeyframeIntervalTicks = 60 * TickRate.TicksPerSecond;

    public ReplayRecorder(
        Match match,
        int hashIntervalTicks = StateHashLog.DefaultIntervalTicks,
        int keyframeIntervalTicks = DefaultKeyframeIntervalTicks)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentOutOfRangeException.ThrowIfLessThan(keyframeIntervalTicks, 1);
        _match = match;
        _hashes = new StateHashLog(hashIntervalTicks);
        KeyframeIntervalTicks = keyframeIntervalTicks;
    }

    /// <summary>Match time between two Keyframes the recording keeps.</summary>
    public int KeyframeIntervalTicks { get; }

    /// <summary>The Keyframes kept so far, earliest first.</summary>
    public IReadOnlyList<SimulationKeyframe> Keyframes => _keyframes;

    public IReadOnlyList<AppliedOrder> Orders => _orders;

    public StateHashLog Hashes => _hashes;

    /// <summary>How many ticks the recording covers.</summary>
    public long LengthTicks => _match.Tick;

    /// <summary>
    /// Records the tick <paramref name="result"/> closed: its applied orders, the state hash when due
    /// or when the match ended in it, and a Keyframe when one is due.
    /// </summary>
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

        KeepKeyframeIfDue();
    }

    /// <summary>
    /// Keeps the state between this tick and the next as a Keyframe on every interval, alongside a
    /// recorded hash of that same state so playback can check it when it seeks there.
    /// </summary>
    private void KeepKeyframeIfDue()
    {
        long tick = _match.Tick;
        if (tick % KeyframeIntervalTicks != 0 || (_keyframes.Count > 0 && _keyframes[^1].Tick >= tick))
        {
            return;
        }

        if (!_hashes.Has(tick))
        {
            _hashes.Record(tick, _match.ComputeStateHash());
        }

        _keyframes.Add(_match.CaptureKeyframe());
    }

    /// <summary>Records the hash of the state now as the last one, unless the log has it already.</summary>
    public void RecordFinalHash()
    {
        if (!_hashes.Has(_match.Tick))
        {
            _hashes.Record(_match.Tick, _match.ComputeStateHash());
        }
    }

    /// <summary>The Replay recorded so far, under <paramref name="header"/> with the Match mode, the Environment, the Event seed, the used Centres and the Factions the Sides play filled in.</summary>
    public Replay Finish(ReplayHeader header) => new(
        header with { Factions = [.. _match.Factions.Select(faction => faction.Id)], Mode = _match.Mode.Id, Environment = _match.Environment.Id, EventSeed = _match.Settings.EventSeed, UsedCentres = [.. _match.Settings.UsedCentres] }, [.. _orders], _hashes.IntervalTicks, [.. _hashes.Entries], [.. _keyframes]);
}
