namespace NexusClash.Simulation.Matches;

/// <summary>Whether a Deposit still has to grow up, and how it came to stand there. The numeric values travel over LAN and are kept in Keyframes.</summary>
public enum DepositYouth : byte
{
    /// <summary>It is grown and nobody planted it, or it is gone.</summary>
    None = 0,

    /// <summary>It came up by itself where one was emptied.</summary>
    Regrown = 1,

    /// <summary>Somebody planted it, and it isn't grown yet.</summary>
    Planted = 2,

    /// <summary>Somebody planted it, and it is grown.</summary>
    PlantedAndGrown = 3,

    /// <summary>A pit fell in there: nothing grows back, and nobody can dig there again.</summary>
    FallenIn = 4,

    /// <summary>It is gone, a piece of a fill, and a shoot is up where it soon stands again.</summary>
    Shoot = 5,
}
