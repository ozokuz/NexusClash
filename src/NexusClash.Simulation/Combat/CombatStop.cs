namespace NexusClash.Simulation.Combat;

/// <summary>Why a Combat robot last stopped, or is waiting; the game shows it as a status note.</summary>
public enum CombatStop
{
    None = 0,

    /// <summary>The Magazine ran empty with Auto-rearm off: it waits for a new Order.</summary>
    MagazineEmpty = 1,

    /// <summary>At a Munitions Factory with too little Ammo in the Stockpile.</summary>
    WaitingForAmmo = 2,

    /// <summary>No finished Munitions Factory of its Side can be reached.</summary>
    NoReachableMunitionsFactory = 3,

    /// <summary>The Munitions Factory it was heading for can no longer be reached, and no other can.</summary>
    MunitionsFactoryUnreachable = 4,
}
