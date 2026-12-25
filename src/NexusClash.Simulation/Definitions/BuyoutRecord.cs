namespace NexusClash.Simulation.Definitions;

/// <summary>How a Side is bought out and when the match closes, in a Match mode won that way. It needs a <see cref="ShareRecord"/>.</summary>
public sealed record BuyoutRecord
{
    /// <summary>How many Shares of a Side a rival Team needs for a Final Call: more than half, so that only one Team can have them.</summary>
    public int SharesNeeded { get; init; }

    /// <summary>How long a Final Call lasts, in seconds, while more than two Teams play the Format.</summary>
    public int FinalCallSeconds { get; init; }

    /// <summary>How long it lasts in a Format with two Teams, where nobody else can step in.</summary>
    public int TwoTeamFinalCallSeconds { get; init; }

    /// <summary>How long a Final Call lasts after another Team stopped one on the same Side, as a share of that one, in thousandths.</summary>
    public int NextCallPerMille { get; init; } = 1000;

    /// <summary>The shortest a Final Call gets that way, in seconds. After one of these is stopped, the next has only what was left of it.</summary>
    public int LeastFinalCallSeconds { get; init; }

    /// <summary>When the Closing Bell ends the match, in seconds from its start.</summary>
    public int ClosingBellSeconds { get; init; }

    /// <summary>How long before the Closing Bell everybody is told of it, in seconds.</summary>
    public int BellNoticeSeconds { get; init; }
}
