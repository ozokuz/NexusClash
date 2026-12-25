using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>How a Side is bought out and when the match closes, in a Match mode won that way. <see cref="BuyoutRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BuyoutDefinition : Resource
{
    /// <summary>How many Shares of a Side a rival Team needs for a Final Call: more than half.</summary>
    [Export(PropertyHint.Range, "6,10,1")] public int SharesNeeded { get; set; }

    /// <summary>How long a Final Call lasts in a match with more than two Teams, in seconds.</summary>
    [Export] public int FinalCallSeconds { get; set; }

    /// <summary>How long it lasts in a match with two Teams, in seconds.</summary>
    [Export] public int TwoTeamFinalCallSeconds { get; set; }

    /// <summary>When the Closing Bell ends the match, in seconds from its start.</summary>
    [Export] public int ClosingBellSeconds { get; set; }

    /// <summary>How long before the Closing Bell everybody is told of it, in seconds.</summary>
    [Export] public int BellNoticeSeconds { get; set; }

    public BuyoutRecord ToRecord() => new()
    {
        SharesNeeded = SharesNeeded,
        FinalCallSeconds = FinalCallSeconds,
        TwoTeamFinalCallSeconds = TwoTeamFinalCallSeconds,
        ClosingBellSeconds = ClosingBellSeconds,
        BellNoticeSeconds = BellNoticeSeconds,
    };
}
