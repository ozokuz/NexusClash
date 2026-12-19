using System;
using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Systems.Lan;

namespace NexusClash.Systems.Replays;

/// <summary>
/// Plays a core <see cref="Replay"/> (ADR 0009): the match is built from the recorded Match settings and
/// Map seed, no Bot is seated, and the core <see cref="RecordedOrderSource"/> feeds the recorded orders
/// in on their ticks as the match's order source. Every recorded state hash is checked; the first
/// mismatch halts the match as <see cref="OutOfSyncMessage"/>. Every <see cref="KeyframeIntervalTicks"/>
/// of match time played it keeps an in-memory <see cref="SimulationKeyframe"/> (never written to the Replay file). Seeking backward restores the
/// nearest earlier keyframe and fast-forwards; seeking ahead fast-forwards, from the latest
/// keyframe when that is further on than playback. Authored in nav_scene.tscn; <see cref="NavSceneRoot"/> loads it.
/// </summary>
public sealed partial class ReplayPlayer : Node, IOrderSource
{
    public const string OutOfSyncMessage = "This Replay is out of sync";

    /// <summary>Most ticks a seek runs per frame, so a long seek keeps drawing.</summary>
    public const int SeekTicksPerFrame = 600;

    /// <summary>Match time between two keyframes: 30 s.</summary>
    public const int KeyframeIntervalTicks = ReplayPlayback.KeyframeIntervalTicks;

    private readonly List<SimulationKeyframe> _keyframes = new();

    private Replay? _replay;
    private MatchController? _match;
    private RecordedOrderSource? _orders;
    private int _nextHash;
    private long? _seekTarget;

    public Replay? Replay => _replay;
    public bool IsPlaying => _replay != null;

    /// <summary>How many ticks the recorded match ran.</summary>
    public long LengthTicks => _replay?.Header.LengthTicks ?? 0;

    /// <summary>The tick playback has reached.</summary>
    public long CurrentTick => _match?.CurrentTick ?? 0;

    /// <summary>How many recorded hashes playback has reproduced so far.</summary>
    public int VerifiedHashCount { get; private set; }

    /// <summary>True once a hash differed from the recording; the match is halted.</summary>
    public bool IsOutOfSync => OutOfSyncTick != null;

    /// <summary>The tick whose hash first differed, or null.</summary>
    public long? OutOfSyncTick { get; private set; }

    /// <summary>True while a seek fast-forwards.</summary>
    public bool IsSeeking => _seekTarget != null;

    /// <summary>The keyframes taken so far, earliest first.</summary>
    public IReadOnlyList<SimulationKeyframe> Keyframes => _keyframes;

    /// <summary>Raised once when playback goes out of sync.</summary>
    public event Action? OutOfSync;

    /// <summary>Why <paramref name="candidate"/> can't be played by this build, or empty when it can.</summary>
    public static string WhyUnplayable(Replay candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        return candidate.Header.IsPlayable
            ? string.Empty
            : $"This Replay was recorded on {GameReplays.VersionOf(candidate.Header)}; it plays only on that version.";
    }

    /// <summary>
    /// Opens <paramref name="recorded"/> in the match scene, leaving any LAN session first (a Replay
    /// plays alone). Returns why it can't be played, or empty when it opens.
    /// </summary>
    public static string Watch(Node? context, Replay recorded)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        string problem = WhyUnplayable(recorded);
        if (problem.Length > 0)
        {
            return problem;
        }

        var lan = LanSession.From(context);
        if (lan != null && lan.IsLanMatch)
        {
            lan.LeaveMatch(() => SceneRoutes.LoadReplay(recorded));
        }
        else
        {
            SceneRoutes.LoadReplay(recorded);
        }

        return string.Empty;
    }

    /// <summary>
    /// Plays <paramref name="recorded"/> on <paramref name="target"/>, which must not have initialized
    /// yet and must be built from <see cref="GameReplays.PlaybackSettings"/>. Throws when this build
    /// can't play it (another Game version).
    /// </summary>
    public void Load(Replay recorded, MatchController target)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        ArgumentNullException.ThrowIfNull(target);
        string problem = WhyUnplayable(recorded);
        if (problem.Length > 0)
        {
            throw new InvalidOperationException(problem);
        }

        if (target.IsInitialized)
        {
            throw new InvalidOperationException("A Replay must be loaded before its match initializes.");
        }

        Unload();
        _replay = recorded;
        _match = target;
        _orders = new RecordedOrderSource(recorded);
        target.PlayOrdersFrom(this, recorded.Header.SidesKnowingEnemyHqs());
        target.TickCompleted += OnTickCompleted;
    }

    /// <summary>
    /// Seeks to <paramref name="tick"/> (capped to the Replay): backward by restoring the nearest
    /// earlier keyframe, ahead from the latest keyframe when that is further on, then fast-forwarding
    /// the rest over the next frames. False when out of sync or already there.
    /// </summary>
    public bool SeekTo(long tick)
    {
        if (_match == null || _replay == null || IsOutOfSync)
        {
            return false;
        }

        long target = Math.Clamp(tick, 0, LengthTicks);
        if (target == _match.CurrentTick)
        {
            _seekTarget = null;
            return false;
        }

        // Nothing from the moment the seek leaves plays on.
        _match.ClearRunningEffects();
        SimulationKeyframe? start = LatestKeyframeAtOrBefore(target);
        if (start != null && (target < _match.CurrentTick || start.Tick > _match.CurrentTick))
        {
            Restore(start);
        }

        _seekTarget = target > _match.CurrentTick ? target : null;
        return true;
    }

    /// <summary>Runs one frame's worth of a seek; <see cref="_Process"/> calls it every frame.</summary>
    public void AdvanceSeek()
    {
        if (_match == null || _seekTarget is not long target)
        {
            return;
        }

        long remaining = target - _match.CurrentTick;
        if (remaining > 0 && !_match.IsSimulationHalted)
        {
            // The skipped ticks redraw the views but play none of their effects.
            _match.EffectsSuppressed = true;
            try
            {
                _match.RunTicks((int)Math.Min(remaining, SeekTicksPerFrame));
            }
            finally
            {
                _match.EffectsSuppressed = false;
            }
        }

        if (_match.CurrentTick >= target || _match.IsSimulationHalted)
        {
            _seekTarget = null;
        }
    }

    /// <summary>Plays the Replay again from the start: reloads the match scene with it.</summary>
    public static void Restart() => SceneRoutes.LoadMatchScene();

    public override void _Process(double delta) => AdvanceSeek();

    public override void _ExitTree() => Unload();

    /// <summary>
    /// The match's order source while it plays: between ticks a keyframe is taken when one is due,
    /// then the recorded orders of the tick and phase are fed in.
    /// </summary>
    void IOrderSource.Produce(NexusClash.Simulation.Matches.Match match, MatchOrderPhase phase, IOrderSink sink)
    {
        if (_orders == null)
        {
            return;
        }

        if (phase == MatchOrderPhase.BetweenTicks)
        {
            TakeKeyframeIfDue(match);
        }

        _orders.Produce(match, phase, sink);
    }

    private void OnTickCompleted(MatchController target)
    {
        if (_replay == null)
        {
            return;
        }

        while (_nextHash < _replay.Hashes.Count && _replay.Hashes[_nextHash].Tick < target.CurrentTick)
        {
            _nextHash++;
        }

        if (_nextHash < _replay.Hashes.Count && _replay.Hashes[_nextHash].Tick == target.CurrentTick)
        {
            StateHashEntry expected = _replay.Hashes[_nextHash++];
            if (target.ComputeStateHash() != expected.Hash)
            {
                OutOfSyncTick = expected.Tick;
                _seekTarget = null;
                target.HaltSimulation();
                GD.PushWarning($"{OutOfSyncMessage}: tick {expected.Tick}.");
                OutOfSync?.Invoke();
                return;
            }

            VerifiedHashCount++;
        }

        if (target.CurrentTick >= LengthTicks)
        {
            target.HaltSimulation();
        }
    }

    private void TakeKeyframeIfDue(NexusClash.Simulation.Matches.Match match)
    {
        long tick = match.Tick;
        if (tick % KeyframeIntervalTicks != 0 || (_keyframes.Count > 0 && _keyframes[^1].Tick >= tick))
        {
            return;
        }

        _keyframes.Add(match.CaptureKeyframe());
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

    /// <summary>Puts the match back to <paramref name="keyframe"/> and the order and hash checks with it.</summary>
    private void Restore(SimulationKeyframe keyframe)
    {
        if (_match == null || _replay == null)
        {
            return;
        }

        _match.RestoreKeyframe(keyframe);
        // The keyframe is taken before its tick's orders apply and after its hash was checked.
        _orders?.RewindTo(keyframe.Tick);

        _nextHash = 0;
        while (_nextHash < _replay.Hashes.Count && _replay.Hashes[_nextHash].Tick <= keyframe.Tick)
        {
            _nextHash++;
        }

        VerifiedHashCount = _nextHash;
    }

    private void Unload()
    {
        if (_match != null)
        {
            _match.TickCompleted -= OnTickCompleted;
        }

        _match = null;
        _replay = null;
        _orders = null;
        _nextHash = 0;
        _seekTarget = null;
        _keyframes.Clear();
        VerifiedHashCount = 0;
        OutOfSyncTick = null;
    }
}
