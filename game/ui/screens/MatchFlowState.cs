namespace NexusClash.Ui.Screens;

/// <summary>Active overlay screen coordinated by <see cref="MatchFlowController"/>.</summary>
public enum MatchFlowScreen
{
    Playing = 0,
    Paused = 1,
    Victory = 2,
    Defeat = 3,
    Interrupted = 4
}

/// <summary>Destructive pause-menu action awaiting confirmation in <see cref="Pause.ConfirmDialog"/>.</summary>
public enum MatchFlowConfirm
{
    None = 0,
    Restart = 1,
    QuitToTitle = 2,
    Surrender = 3,
    /// <summary>LAN result screen: the Host's Quit to title or the Guest's Leave, which ends the session for both.</summary>
    LeaveSession = 4
}

/// <summary>Whose result screen it is, which decides its way out (Restart, Back to Match setup, Quit, Leave).</summary>
public enum ResultScreenRole
{
    Solo = 0,
    LanHost = 1,
    LanGuest = 2
}
