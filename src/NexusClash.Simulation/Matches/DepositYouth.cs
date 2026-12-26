namespace NexusClash.Simulation.Matches;

/// <summary>Whether a Deposit still has to grow up, and how it came to stand there. The numeric values travel over LAN and are kept in Keyframes.</summary>
public enum DepositYouth : byte
{
    /// <summary>It is grown, or gone.</summary>
    None = 0,

    /// <summary>It came up by itself where one was emptied.</summary>
    Regrown = 1,

    /// <summary>Somebody planted it.</summary>
    Planted = 2,
}
