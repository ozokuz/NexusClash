namespace NexusClash.Simulation.Definitions;

/// <summary>What becomes of a Deposit as it is gathered. A Good names its Deposits' kind, and the Match mode decides whether that counts (<see cref="MatchModeRecord.DepositGrowth"/>).</summary>
public enum DepositKind
{
    /// <summary>It is worked until it is empty, and then it is gone.</summary>
    Finite,

    /// <summary>It lives: it grows from what is left, and comes back small a long while after it was emptied.</summary>
    Renewable,

    /// <summary>It never runs out, but gives only so much in a while, however many gather from it.</summary>
    Steady,
}
