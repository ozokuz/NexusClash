using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;

namespace NexusClash.Simulation.Replays;

/// <summary>
/// Plays a <see cref="Replay"/> on a match built anew from its settings (ADR 0009): the recorded
/// orders are fed in on their ticks with no Bots, and every recorded state hash is checked; the first
/// mismatch stops playback out of sync. It starts with the Keyframes the Replay file persisted, and
/// every <see cref="KeyframeIntervalTicks"/> of match time played it keeps another in memory.
/// <see cref="SeekTo"/> restores the nearest keyframe, checks the restored state against the hash
/// recorded at its tick, and fast-forwards, its ticks' events dropped.
/// <para>
/// It runs the match itself (<see cref="Step"/>, <see cref="SeekTo"/>), or a caller that runs the
/// match's ticks (the game, which redraws as it goes) feeds <see cref="Orders"/> to its runner, calls
/// <see cref="CheckTick"/> after every tick and seeks through <see cref="SeekStart"/> and
/// <see cref="Rewound"/>.
/// </para>
/// </summary>
public sealed class ReplayPlayback : IOrderSource
{
    /// <summary>Match time between two keyframes: 30 s.</summary>
    public const int KeyframeIntervalTicks = 30 * TickRate.TicksPerSecond;

    private readonly RecordedOrderSource _orders;
    private MatchRunner? _runner;
    private readonly List<SimulationKeyframe> _keyframes = new();
    private int _nextHash;

    /// <summary>
    /// Plays <paramref name="replay"/> on <paramref name="match"/>, which must not have run a tick and
    /// must be built from the Replay's settings, Match mode, Environment, Event seed and Factions. Throws when this build can't play it.
    /// </summary>
    public ReplayPlayback(Replay replay, Match match)
    {
        ArgumentNullException.ThrowIfNull(replay);
        ArgumentNullException.ThrowIfNull(match);
        if (!replay.Header.IsPlayable)
        {
            throw new InvalidOperationException(
                $"This Replay was recorded on simulation {replay.Header.SimulationVersion} with Map generator {replay.Header.MapGeneratorVersion}; it plays only on those versions.");
        }

        if (match.Tick != 0)
        {
            throw new InvalidOperationException("A Replay plays from a match that has not started.");
        }

        if (!replay.Header.Factions.SequenceEqual(match.Factions.Select(faction => faction.Id)))
        {
            throw new InvalidOperationException("The match's Sides do not play the Factions the Replay recorded.");
        }

        if (replay.Header.Mode != match.Mode.Id)
        {
            throw new InvalidOperationException("The match is not in the Match mode the Replay recorded.");
        }

        if (replay.Header.Environment != match.Environment.Id)
        {
            throw new InvalidOperationException("The match is not in the Environment the Replay recorded.");
        }

        if (replay.Header.EventSeed != match.Settings.EventSeed)
        {
            throw new InvalidOperationException("The match does not start from the Event seed the Replay recorded.");
        }

        if (!replay.Header.UsedCentres.SequenceEqual(match.Settings.UsedCentres))
        {
            throw new InvalidOperationException("The match does not start from the used Centres the Replay recorded.");
        }

        Replay = replay;
        Match = match;
        _orders = new RecordedOrderSource(replay);

        // The start, so a seek back has a keyframe even when a forward jump skipped the early ones.
        _keyframes.Add(match.CaptureKeyframe());
        _keyframes.AddRange(replay.Keyframes.Where(k => k.Tick > 0));
    }

    /// <summary>
    /// The order source of a match the caller runs: between ticks it takes a keyframe when one is due,
    /// then it feeds the recorded orders of the tick and phase in.
    /// </summary>
    public IOrderSource Orders => this;

    public Replay Replay { get; }
    public Match Match { get; }

    public long LengthTicks => Replay.Header.LengthTicks;

    /// <summary>How many recorded hashes playback has reproduced so far.</summary>
    public int VerifiedHashCount { get; private set; }

    /// <summary>The tick whose hash first differed from the recording, or null.</summary>
    public long? OutOfSyncTick { get; private set; }

    public bool IsOutOfSync => OutOfSyncTick != null;

    /// <summary>True once playback reached the Replay's end or went out of sync.</summary>
    public bool IsFinished => IsOutOfSync || Match.Tick >= LengthTicks;

    /// <summary>The keyframes the Replay persisted and those taken since, earliest first.</summary>
    public IReadOnlyList<SimulationKeyframe> Keyframes => _keyframes;

    /// <summary>Runs one tick and checks its hash; false when playback has finished.</summary>
    public bool Step() => StepResult() != null;

    /// <summary>Runs one tick, checks its hash and returns what it closed; null when playback has finished.</summary>
    public TickResult? StepResult()
    {
        if (IsFinished)
        {
            return null;
        }

        _runner ??= new MatchRunner(Match, [this], record: false);
        TickResult result = _runner.Step();
        CheckTick();
        return result;
    }

    /// <summary>Plays to the end or the first mismatch.</summary>
    public void PlayToEnd()
    {
        while (Step())
        {
        }
    }

    /// <summary>
    /// Seeks to <paramref name="tick"/> (capped to the Replay), its skipped ticks' results dropped: backward by restoring the nearest earlier
    /// keyframe, ahead from the latest keyframe when that is further on, then fast-forwarding the rest.
    /// False when out of sync.
    /// </summary>
    public bool SeekTo(long tick)
    {
        if (IsOutOfSync)
        {
            return false;
        }

        long target = SimMath.Clamp(tick, 0, LengthTicks);
        if (SeekStart(target) is SimulationKeyframe start)
        {
            try
            {
                Match.RestoreKeyframe(start);
            }
            catch (InvalidDataException)
            {
                Unrestorable(start);
                return false;
            }

            Rewound(start);
        }

        while (Match.Tick < target && !IsOutOfSync)
        {
            Step();
        }

        return !IsOutOfSync;
    }

    /// <summary>
    /// The keyframe a seek to <paramref name="target"/> restores before fast-forwarding: the nearest at
    /// or before it, when the seek goes backward or that keyframe is further on than playback. Null
    /// when playback just plays on to the target.
    /// </summary>
    public SimulationKeyframe? SeekStart(long target)
    {
        SimulationKeyframe? start = LatestKeyframeAtOrBefore(target);
        return start != null && (target < Match.Tick || start.Tick > Match.Tick) ? start : null;
    }

    /// <summary>
    /// After the match was put back to <paramref name="keyframe"/> (by the caller, which may redraw):
    /// rewinds the order feed and the hash checks with it, and checks the restored state against the
    /// hash recorded at the keyframe's tick (or the keyframe's own, when none was recorded there). A
    /// mismatch puts playback out of sync at that tick. False once out of sync.
    /// </summary>
    public bool Rewound(SimulationKeyframe keyframe)
    {
        ArgumentNullException.ThrowIfNull(keyframe);
        if (IsOutOfSync)
        {
            return false;
        }

        // The keyframe is taken before its tick's orders apply and after its hash was checked.
        _orders.RewindTo(keyframe.Tick);
        _nextHash = 0;
        while (_nextHash < Replay.Hashes.Count && Replay.Hashes[_nextHash].Tick <= keyframe.Tick)
        {
            _nextHash++;
        }

        VerifiedHashCount = _nextHash;
        ulong expected = _nextHash > 0 && Replay.Hashes[_nextHash - 1].Tick == keyframe.Tick
            ? Replay.Hashes[_nextHash - 1].Hash
            : keyframe.StateHash;
        if (Match.ComputeStateHash() != expected)
        {
            OutOfSyncTick = keyframe.Tick;
            return false;
        }

        return true;
    }

    /// <summary>
    /// When <paramref name="keyframe"/>'s state would not unpack (a damaged Replay file) and the
    /// match was left as it was: playback goes out of sync at the keyframe's tick.
    /// </summary>
    public void Unrestorable(SimulationKeyframe keyframe)
    {
        ArgumentNullException.ThrowIfNull(keyframe);
        OutOfSyncTick ??= keyframe.Tick;
    }

    /// <summary>
    /// Checks the hash recorded for the tick the match just ran, if any. False once out of sync, from
    /// the first mismatch on.
    /// </summary>
    public bool CheckTick()
    {
        if (IsOutOfSync)
        {
            return false;
        }

        CheckHash();
        return !IsOutOfSync;
    }

    void IOrderSource.Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
    {
        if (phase == MatchOrderPhase.BetweenTicks)
        {
            TakeKeyframeIfDue();
        }

        _orders.Produce(match, phase, sink);
    }

    private void TakeKeyframeIfDue()
    {
        long tick = Match.Tick;
        if (tick % KeyframeIntervalTicks != 0)
        {
            return;
        }

        int at = _keyframes.Count;
        while (at > 0 && _keyframes[at - 1].Tick >= tick)
        {
            if (_keyframes[at - 1].Tick == tick)
            {
                return;
            }

            at--;
        }

        _keyframes.Insert(at, Match.CaptureKeyframe());
    }

    private void CheckHash()
    {
        IReadOnlyList<StateHashEntry> hashes = Replay.Hashes;
        while (_nextHash < hashes.Count && hashes[_nextHash].Tick < Match.Tick)
        {
            _nextHash++;
        }

        if (_nextHash >= hashes.Count || hashes[_nextHash].Tick != Match.Tick)
        {
            return;
        }

        StateHashEntry expected = hashes[_nextHash++];
        if (Match.ComputeStateHash() != expected.Hash)
        {
            OutOfSyncTick = expected.Tick;
            return;
        }

        VerifiedHashCount++;
    }

    private SimulationKeyframe? LatestKeyframeAtOrBefore(long tick)
    {
        for (int i = _keyframes.Count - 1; i >= 0; i--)
        {
            if (_keyframes[i].Tick <= tick)
            {
                return _keyframes[i];
            }
        }

        return null;
    }
}
