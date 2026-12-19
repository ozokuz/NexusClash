using System;
using Godot;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.Simulation.Replays;

namespace NexusClash.Systems.Replays;

/// <summary>
/// Saves the match the Host runs as a Replay (ADR 0009). The match's runner records it (the core
/// <see cref="Simulation.Replays.ReplayRecorder"/>: every applied order, the state hash every second
/// and after the tick the match ended in); when the match ends this node saves the Replay to
/// <see cref="Library"/> and, as LAN Host, sends it to every Guest. A LAN Guest and a Replay being
/// played record nothing. Authored in nav_scene.tscn; <see cref="NavSceneRoot"/> starts it.
/// </summary>
public sealed partial class ReplayRecorder : Node
{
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
    /// Starts watching <paramref name="target"/>, built from <paramref name="matchSettings"/>, to save
    /// its Replay; does nothing on a LAN Guest or while the match plays a Replay.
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
        target.MatchEnded += OnMatchEnded;
    }

    /// <summary>The Replay of the match so far, or null when nothing is being recorded.</summary>
    public Replay? Snapshot()
    {
        if (_match == null || _settings == null || _match.Recorder is not Simulation.Replays.ReplayRecorder recorder)
        {
            return null;
        }

        ReplayHeader header = GameReplays.NewHeader(
            _settings,
            [.. _match.Simulation?.Settings.SidesKnowingEnemyHqs ?? []],
            DateTime.UtcNow,
            recorder.LengthTicks,
            _match.HasMatchEnded && _match.Result != MatchResult.Interrupted,
            _match.WinningSide,
            _match.EndReason);
        return recorder.Finish(header);
    }

    public override void _ExitTree() => Stop();

    /// <summary>The match ended: the runner has recorded the tick it ended in, its final hash included.</summary>
    private void OnMatchEnded(MatchResult result) => Save();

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
            _match.MatchEnded -= OnMatchEnded;
        }

        _match = null;
    }
}
