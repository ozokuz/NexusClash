using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;

namespace NexusClash.Systems.Replays;

/// <summary>
/// Records the match the Host runs (ADR 0009) as a core <see cref="Replay"/>: every order the match
/// applies with its tick, and the core <see cref="StateHashLog"/> every second and after the final tick. When the match ends it saves the Replay to <see cref="Library"/> and,
/// as LAN Host, sends it to every Guest. A LAN Guest and a Replay being played record nothing.
/// Authored in nav_scene.tscn; <see cref="NavSceneRoot"/> starts it.
/// </summary>
public sealed partial class ReplayRecorder : Node
{
    private readonly List<AppliedOrder> _orders = new();
    private StateHashLog _hashes = new();
    private MatchController? _match;
    private MatchSettings? _settings;

    /// <summary>Where the Replay is saved when the match ends.</summary>
    public ReplayLibrary Library { get; set; } = ReplayLibrary.Default;

    public bool IsRecording => _match != null;

    /// <summary>The Replay saved when the match ended, or null before then.</summary>
    public ReplayEntry? Saved { get; private set; }

    /// <summary>Raised once the match has ended and its Replay is saved.</summary>
    public event Action<ReplayEntry>? ReplaySaved;

    /// <summary>
    /// Starts recording <paramref name="target"/>, built from <paramref name="matchSettings"/>; does
    /// nothing on a LAN Guest or while the match plays a Replay. Call before its first tick.
    /// </summary>
    public void Begin(MatchController target, MatchSettings matchSettings)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(matchSettings);
        Stop();
        var lan = LanSession.From(target);
        if (target.IsPlayingRecordedOrders || (lan != null && lan.IsLanGuest))
        {
            return;
        }

        _match = target;
        _settings = matchSettings;
        _orders.Clear();
        _hashes = new StateHashLog();
        target.OrderRecorded += OnOrderRecorded;
        target.TickCompleted += OnTickCompleted;
        target.MatchEnded += OnMatchEnded;
    }

    /// <summary>The Replay of the match so far, or null when nothing is being recorded.</summary>
    public Replay? Snapshot()
    {
        if (_match == null || _settings == null)
        {
            return null;
        }

        long length = _match.CurrentTick + (_match.IsInTick ? 1 : 0);
        ReplayHeader header = GameReplays.NewHeader(
            _settings,
            [.. _match.Simulation?.Settings.SidesKnowingEnemyHqs ?? []],
            DateTime.UtcNow,
            length,
            _match.HasMatchEnded && _match.Result != MatchResult.Interrupted,
            _match.WinningSide,
            _match.EndReason);
        return new Replay(header, [.. _orders], _hashes.IntervalTicks, [.. _hashes.Entries]);
    }

    public override void _ExitTree() => Stop();

    private void OnOrderRecorded(AppliedOrder order) => _orders.Add(order);

    private void OnTickCompleted(MatchController match)
    {
        if (match.Simulation != null)
        {
            _hashes.RecordIfDue(match.Simulation);
        }
    }

    /// <summary>
    /// The match ended: a match that ends inside a tick is saved once that tick completes, so the
    /// Replay's last state hash is the state after the final tick.
    /// </summary>
    private void OnMatchEnded(MatchResult result)
    {
        if (_match != null && _match.IsInTick)
        {
            _match.TickCompleted -= SaveAfterFinalTick;
            _match.TickCompleted += SaveAfterFinalTick;
            return;
        }

        Save();
    }

    /// <summary>
    /// The match ended inside the tick that just completed: its state hash is recorded as the last
    /// one. A match ended between ticks (a Surrender order) adds none, since playback feeds that order
    /// at the start of a tick the Replay never runs.
    /// </summary>
    private void SaveAfterFinalTick(MatchController match)
    {
        match.TickCompleted -= SaveAfterFinalTick;
        if (!_hashes.Has(match.CurrentTick))
        {
            _hashes.Record(match.CurrentTick, match.ComputeStateHash());
        }

        Save();
    }

    private void Save()
    {
        Replay? replay = Snapshot();
        MatchController? ended = _match;
        Stop();
        if (replay == null || ended == null)
        {
            return;
        }

        try
        {
            Saved = new ReplayEntry(Library.Save(replay), replay.Header);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Could not save the Replay: {ex.Message}");
        }

        var lan = LanSession.From(ended);
        if (lan != null && lan.IsLanHost)
        {
            lan.SendReplayToGuests(replay);
        }

        if (Saved != null)
        {
            ReplaySaved?.Invoke(Saved);
        }
    }

    private void Stop()
    {
        if (_match != null)
        {
            _match.OrderRecorded -= OnOrderRecorded;
            _match.TickCompleted -= OnTickCompleted;
            _match.MatchEnded -= OnMatchEnded;
            _match.TickCompleted -= SaveAfterFinalTick;
        }

        _match = null;
    }
}
