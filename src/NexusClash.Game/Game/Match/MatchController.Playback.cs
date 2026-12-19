using System;
using System.Collections.Generic;

namespace NexusClash.Match;

/// <summary>
/// Pause and playback speed for a match with no human in any Seat (ADR 0009): the clock runs 0.5×
/// to 8× by running several whole ticks per frame, so the match plays out the same at any speed.
/// A change is held until the start of the next frame, so it never lands inside a tick or splits a
/// frame's run of ticks.
/// </summary>
public sealed partial class MatchController
{
    private float _playbackSpeed = 1f;
    private bool _playbackPaused;
    private bool _playbackChangePending;

    /// <summary>Raised when the playback speed or pause changes.</summary>
    public event Action? PlaybackChanged;

    /// <summary>The speed steps from the match rules, slowest first; 1 is normal.</summary>
    public IReadOnlyList<float> PlaybackSpeeds => _config?.PlaybackSpeeds ?? MatchConfigSnapshot.GetDefault().PlaybackSpeeds;

    /// <summary>The chosen speed step; it applies from the next frame.</summary>
    public float PlaybackSpeed => _playbackSpeed;

    /// <summary>True while the playback is paused; it applies from the next frame.</summary>
    public bool IsPlaybackPaused => _playbackPaused;

    /// <summary>
    /// True when no human holds a Seat in a Solo match, so the match can be paused and sped up. A LAN
    /// match runs at normal speed even with only Bots in its Seats: Guests draw the Host's snapshots
    /// in real time (ADR 0009).
    /// </summary>
    public bool CanChangePlaybackSpeed =>
        _config != null && !_config.Seats.HasHuman && !(ActiveLanSession?.IsLanMatch ?? false);

    /// <summary>Chooses a speed step; false when a human holds a Seat or the speed isn't a step.</summary>
    public bool SetPlaybackSpeed(float speed)
    {
        if (!CanChangePlaybackSpeed || !ContainsStep(speed))
        {
            return false;
        }

        if (_playbackSpeed != speed)
        {
            _playbackSpeed = speed;
            RequestPlaybackChange();
        }
        return true;
    }

    /// <summary>Pauses or resumes the playback; false when a human holds a Seat.</summary>
    public bool SetPlaybackPaused(bool paused)
    {
        if (!CanChangePlaybackSpeed)
        {
            return false;
        }

        if (_playbackPaused != paused)
        {
            _playbackPaused = paused;
            RequestPlaybackChange();
        }
        return true;
    }

    private bool ContainsStep(float speed)
    {
        foreach (float step in PlaybackSpeeds)
        {
            if (step == speed)
            {
                return true;
            }
        }
        return false;
    }

    private void RequestPlaybackChange()
    {
        _playbackChangePending = true;
        PlaybackChanged?.Invoke();
    }

    /// <summary>Called at the start of a frame, before the clock turns frame time into ticks.</summary>
    private void ApplyPendingPlayback()
    {
        if (!_playbackChangePending)
        {
            return;
        }

        _playbackChangePending = false;
        _clock.Speed = _playbackPaused ? 0f : _playbackSpeed;
    }
}
