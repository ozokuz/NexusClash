namespace NexusClash.Simulation.Victory;

/// <summary>Why a match ended. The numeric values are saved in Replays and travel over LAN.</summary>
public enum MatchEndReason
{
    None = 0,
    HqDestroyed = 1,
    Surrendered = 2,
    BoughtOut = 3,
    ClosingBell = 4,
    Renown = 5
}
