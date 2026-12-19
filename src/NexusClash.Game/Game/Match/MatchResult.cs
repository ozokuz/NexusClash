namespace NexusClash.Match;

/// <summary>Terminal outcome of a match from the local player's perspective.</summary>
public enum MatchResult
{
    None = 0,
    Victory = 1,
    Defeat = 2,
    Interrupted = 3,

    /// <summary>A Side won while the local player spectated; <see cref="MatchController.WinningSide"/> says which.</summary>
    Spectated = 4,

    /// <summary>The last Teams standing were all Defeated in the same tick: nobody won.</summary>
    Draw = 5
}
