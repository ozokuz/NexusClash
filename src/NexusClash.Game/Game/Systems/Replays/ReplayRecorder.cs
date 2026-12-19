using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Systems.Lan;

namespace NexusClash.Systems.Replays;

/// <summary>
/// Records the match the Host runs (ADR 0009): every order each Side gives with its tick, and the
/// state hash every second. When the match ends it saves the Replay to <see cref="Library"/> and,
/// as LAN Host, sends it to every Guest. A LAN Guest and a Replay being played record nothing.
/// Authored in nav_scene.tscn; <see cref="NavSceneRoot"/> starts it.
/// </summary>
public sealed partial class ReplayRecorder : Node
{
    private readonly List<RecordedOrder> orders = new();
    private StateHashLog hashes = new();
    private MatchController? match;
    private MatchSettings? settings;

    /// <summary>Where the Replay is saved when the match ends.</summary>
    public ReplayLibrary Library { get; set; } = ReplayLibrary.Default;

    public bool IsRecording => match != null;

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

        match = target;
        settings = matchSettings;
        orders.Clear();
        hashes = new StateHashLog();
        hashes.Attach(target);
        target.OrderRecorded += OnOrderRecorded;
        target.MatchEnded += OnMatchEnded;
    }

    /// <summary>The Replay of the match so far, or null when nothing is being recorded.</summary>
    public Replay? Snapshot()
    {
        if (match == null || settings == null)
        {
            return null;
        }

        long length = match.CurrentTick + (match.IsInTick ? 1 : 0);
        ReplayHeader header = new(
            LanBuildVersion.Current,
            DateTime.UtcNow,
            settings,
            length,
            match.HasMatchEnded && match.Result != MatchResult.Interrupted,
            match.WinningSide,
            match.EndReason);
        return new Replay(header, [.. orders], hashes.IntervalTicks, [.. hashes.Entries]);
    }

    public override void _ExitTree() => Stop();

    private void OnOrderRecorded(RecordedOrder order) => orders.Add(order);

    private void OnMatchEnded(MatchResult result)
    {
        Replay? replay = Snapshot();
        MatchController? ended = match;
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
        hashes.Detach();
        if (match != null)
        {
            match.OrderRecorded -= OnOrderRecorded;
            match.MatchEnded -= OnMatchEnded;
        }

        match = null;
    }
}
