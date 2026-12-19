using System;
using System.IO;
using Godot;
using NexusClash.App;
using NexusClash.Systems.Replays;
using NexusClash.Simulation.Replays;
using ReplayRecorder = NexusClash.Systems.Replays.ReplayRecorder;

namespace NexusClash.Ui.Screens;

/// <summary>
/// Watch Replay on the result screen: the Host's recorder offers the match's Replay once it is
/// saved, and a LAN Guest's session once the Host's Replay arrives. Watching it leaves any LAN
/// session and plays the Replay (<see cref="ReplayPlayer.Watch"/>).
/// </summary>
public sealed partial class MatchFlowController
{
    private ReplayRecorder? _boundRecorder;

    /// <summary>The Replay Watch Replay plays, or null while there is none to watch.</summary>
    public ReplayEntry? OfferedReplay { get; private set; }

    /// <summary>Offers the Replay <paramref name="recorder"/> saves when the match ends.</summary>
    public void BindReplayRecorder(ReplayRecorder? recorder)
    {
        UnbindReplayRecorder();
        _boundRecorder = recorder;
        if (recorder == null)
        {
            return;
        }

        recorder.ReplaySaved += OfferReplay;
        if (recorder.Saved != null)
        {
            OfferReplay(recorder.Saved);
        }
    }

    /// <summary>Shows Watch Replay for <paramref name="entry"/>, or hides it when null.</summary>
    public void OfferReplay(ReplayEntry? entry)
    {
        OfferedReplay = entry;
        _victoryScreen.ShowWatchReplay(entry != null);
        _defeatScreen.ShowWatchReplay(entry != null);
    }

    /// <summary>The result screen's Watch Replay: plays the offered Replay.</summary>
    public void WatchReplay()
    {
        if (OfferedReplay is not ReplayEntry entry || !IsOnResultScreen)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        HideLeaveSessionConfirm();
        string problem;
        try
        {
            problem = ReplayPlayer.Watch(this, ReplayLibrary.Load(entry.Path));
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            problem = ex.Message;
        }

        if (problem.Length == 0)
        {
            return;
        }

        GD.PushWarning($"Could not watch the Replay: {problem}");
        OfferReplay(null);
    }

    private void UnbindReplayRecorder()
    {
        if (_boundRecorder != null)
        {
            _boundRecorder.ReplaySaved -= OfferReplay;
        }

        _boundRecorder = null;
    }
}
