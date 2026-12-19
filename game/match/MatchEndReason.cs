namespace NexusClash.Match;

/// <summary>Why a match ended with a winner. An Interrupted match has no end reason.</summary>
public enum MatchEndReason
{
    None = 0,
    HqDestroyed = 1,
    Surrendered = 2
}
