namespace NexusClash.App;

/// <summary>Sound effect cue identifiers played and rate-limited by <see cref="NexusClashAudio"/>.</summary>
public enum AudioCue
{
    UiClick = 0,
    Gather = 1,
    Build = 2,
    Shoot = 3,
    Hit = 4,
    Victory = 5,
    Defeat = 6,
    /// <summary>Short low buzz for any refused action; at most once every 0.3 s.</summary>
    Error = 7,
    /// <summary>Two-tone chime for "HQ under attack"; at most once every 10 s.</summary>
    Alert = 8
}
