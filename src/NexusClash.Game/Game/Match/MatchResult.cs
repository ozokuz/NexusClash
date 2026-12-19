using NexusClash.Simulation;
using NexusClash.Simulation.Victory;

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

/// <summary>What a <see cref="MatchOutcome"/>, the same for everyone, means for one viewer.</summary>
public static class MatchResults
{
    /// <summary>
    /// The result <paramref name="outcome"/> shows the player holding <paramref name="seat"/> in a
    /// match of <paramref name="format"/>, or a Spectator when <paramref name="seat"/> is null.
    /// </summary>
    public static MatchResult For(MatchOutcome outcome, SideId? seat, MatchFormat format)
    {
        if (!outcome.IsOver)
        {
            return MatchResult.None;
        }

        if (outcome.WinningTeam is not TeamId winner)
        {
            return MatchResult.Draw;
        }

        if (seat is not SideId side)
        {
            return MatchResult.Spectated;
        }

        return MatchFormats.TeamOf(format, side) == winner ? MatchResult.Victory : MatchResult.Defeat;
    }
}
