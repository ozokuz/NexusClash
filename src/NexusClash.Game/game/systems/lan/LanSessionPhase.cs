namespace NexusClash.Systems.Lan;

/// <summary>Lifecycle phase of a LAN session from Match setup through play, the result screen and back to Match setup.</summary>
public enum LanSessionPhase
{
    Idle = 0,
    HostingWaiting = 1,
    Connecting = 2,
    LoadingArena = 3,
    Playing = 4,
    Interrupted = 5,
    /// <summary>A Guest is connected and both players are in Match setup, before the Host presses Start.</summary>
    InMatchSetup = 6,
    /// <summary>The match has a winner and both players are on the result screen, still connected (ADR 0007).</summary>
    OnResultScreen = 7
}
