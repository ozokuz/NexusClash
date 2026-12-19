using NexusClash.Simulation;
using System;
using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Systems.Lan;

namespace NexusClash.Systems.Replays;

/// <summary>
/// Plays a <see cref="Replay"/> (ADR 0009): the match is built from the recorded Match settings and
/// Map seed, its Bots don't think, and the recorded orders are fed in on their ticks. Every recorded
/// state hash is checked; the first mismatch halts the match as <see cref="OutOfSyncMessage"/>.
/// Every <see cref="KeyframeIntervalTicks"/> of match time played it keeps an in-memory
/// <see cref="MatchKeyframe"/> (never written to the Replay file). Seeking backward restores the
/// nearest earlier keyframe and fast-forwards; seeking ahead fast-forwards, from the latest
/// keyframe when that is further on than playback. Authored in nav_scene.tscn; <see cref="NavSceneRoot"/> loads it.
/// </summary>
public sealed partial class ReplayPlayer : Node, IMatchOrderFeed
{
    public const string OutOfSyncMessage = "This Replay is out of sync";

    /// <summary>Most ticks a seek runs per frame, so a long seek keeps drawing.</summary>
    public const int SeekTicksPerFrame = 600;

    /// <summary>Match time between two keyframes: 30 s.</summary>
    public const int KeyframeIntervalTicks = 30 * TickRate.TicksPerSecond;

    private readonly List<MatchKeyframe> keyframes = new();

    private Replay? replay;
    private MatchController? match;
    private int nextOrder;
    private int nextHash;
    private long? seekTarget;

    public Replay? Replay => replay;
    public bool IsPlaying => replay != null;

    /// <summary>How many ticks the recorded match ran.</summary>
    public long LengthTicks => replay?.Header.LengthTicks ?? 0;

    /// <summary>The tick playback has reached.</summary>
    public long CurrentTick => match?.CurrentTick ?? 0;

    /// <summary>How many recorded hashes playback has reproduced so far.</summary>
    public int VerifiedHashCount { get; private set; }

    /// <summary>True once a hash differed from the recording; the match is halted.</summary>
    public bool IsOutOfSync => OutOfSyncTick != null;

    /// <summary>The tick whose hash first differed, or null.</summary>
    public long? OutOfSyncTick { get; private set; }

    /// <summary>True while a seek fast-forwards.</summary>
    public bool IsSeeking => seekTarget != null;

    /// <summary>The keyframes taken so far, earliest first.</summary>
    public IReadOnlyList<MatchKeyframe> Keyframes => keyframes;

    /// <summary>Raised once when playback goes out of sync.</summary>
    public event Action? OutOfSync;

    /// <summary>Why <paramref name="candidate"/> can't be played by this build, or empty when it can.</summary>
    public static string WhyUnplayable(Replay candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        return candidate.Header.IsPlayable
            ? string.Empty
            : $"This Replay was recorded on {candidate.Header.Version}; it plays only on that version.";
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
    /// yet and must be built from <see cref="Replays.Replay.PlaybackSettings"/>. Throws when this build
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
        replay = recorded;
        match = target;
        target.PlayOrdersFrom(this);
        target.TickCompleted += OnTickCompleted;
    }

    /// <summary>
    /// Seeks to <paramref name="tick"/> (capped to the Replay): backward by restoring the nearest
    /// earlier keyframe, ahead from the latest keyframe when that is further on, then fast-forwarding
    /// the rest over the next frames. False when out of sync or already there.
    /// </summary>
    public bool SeekTo(long tick)
    {
        if (match == null || replay == null || IsOutOfSync)
        {
            return false;
        }

        long target = Math.Clamp(tick, 0, LengthTicks);
        if (target == match.CurrentTick)
        {
            seekTarget = null;
            return false;
        }

        MatchKeyframe? start = LatestKeyframeAtOrBefore(target);
        if (start != null && (target < match.CurrentTick || start.Tick > match.CurrentTick))
        {
            Restore(start);
        }

        seekTarget = target > match.CurrentTick ? target : null;
        return true;
    }

    /// <summary>Runs one frame's worth of a seek; <see cref="_Process"/> calls it every frame.</summary>
    public void AdvanceSeek()
    {
        if (match == null || seekTarget is not long target)
        {
            return;
        }

        long remaining = target - match.CurrentTick;
        if (remaining > 0 && !match.IsSimulationHalted)
        {
            match.RunTicks((int)Math.Min(remaining, SeekTicksPerFrame));
        }

        if (match.CurrentTick >= target || match.IsSimulationHalted)
        {
            seekTarget = null;
        }
    }

    /// <summary>Plays the Replay again from the start: reloads the match scene with it.</summary>
    public static void Restart() => SceneRoutes.LoadMatchScene();

    public override void _Process(double delta) => AdvanceSeek();

    public override void _ExitTree() => Unload();

    void IMatchOrderFeed.FeedOrders(MatchController target, MatchOrderPhase phase)
    {
        if (replay == null)
        {
            return;
        }

        if (phase == MatchOrderPhase.BetweenTicks)
        {
            TakeKeyframeIfDue(target);
        }

        // Orders are kept in the order they applied, which is by tick and then phase.
        while (nextOrder < replay.Orders.Count)
        {
            RecordedOrder recorded = replay.Orders[nextOrder];
            if (recorded.Tick > target.CurrentTick || (recorded.Tick == target.CurrentTick && recorded.Phase > phase))
            {
                break;
            }

            nextOrder++;
            target.ApplyOrder(recorded.Order);
        }
    }

    private void OnTickCompleted(MatchController target)
    {
        if (replay == null)
        {
            return;
        }

        while (nextHash < replay.Hashes.Count && replay.Hashes[nextHash].Tick < target.CurrentTick)
        {
            nextHash++;
        }

        if (nextHash < replay.Hashes.Count && replay.Hashes[nextHash].Tick == target.CurrentTick)
        {
            StateHashEntry expected = replay.Hashes[nextHash++];
            if (target.ComputeStateHash() != expected.Hash)
            {
                OutOfSyncTick = expected.Tick;
                seekTarget = null;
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

    private void TakeKeyframeIfDue(MatchController target)
    {
        long tick = target.CurrentTick;
        if (tick % KeyframeIntervalTicks != 0 || (keyframes.Count > 0 && keyframes[^1].Tick >= tick))
        {
            return;
        }

        keyframes.Add(target.CaptureKeyframe());
    }

    private MatchKeyframe? LatestKeyframeAtOrBefore(long tick)
    {
        for (int i = keyframes.Count - 1; i >= 0; i--)
        {
            if (keyframes[i].Tick <= tick)
            {
                return keyframes[i];
            }
        }

        return null;
    }

    /// <summary>Puts the match back to <paramref name="keyframe"/> and the order and hash checks with it.</summary>
    private void Restore(MatchKeyframe keyframe)
    {
        if (match == null || replay == null)
        {
            return;
        }

        match.RestoreKeyframe(keyframe);
        // The keyframe is taken before its tick's orders apply and after its hash was checked.
        nextOrder = 0;
        while (nextOrder < replay.Orders.Count && replay.Orders[nextOrder].Tick < keyframe.Tick)
        {
            nextOrder++;
        }

        nextHash = 0;
        while (nextHash < replay.Hashes.Count && replay.Hashes[nextHash].Tick <= keyframe.Tick)
        {
            nextHash++;
        }

        VerifiedHashCount = nextHash;
    }

    private void Unload()
    {
        if (match != null)
        {
            match.TickCompleted -= OnTickCompleted;
        }

        match = null;
        replay = null;
        nextOrder = 0;
        nextHash = 0;
        seekTarget = null;
        keyframes.Clear();
        VerifiedHashCount = 0;
        OutOfSyncTick = null;
    }
}
