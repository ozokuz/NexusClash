namespace NexusClash.Simulation.Units;

/// <summary>Why a Unit refused a gathering or Build Order (Assign to Station, Deliver Cargo, Build); the game words each one.</summary>
public enum WorkerOrderRejection
{
    None = 0,

    /// <summary>Assign to Station or Deliver Cargo: the Unit is dead or has no gathering ability.</summary>
    CannotGather,

    /// <summary>Assign to Station: it gathers, but not the Station's Good.</summary>
    CannotGatherGood,

    /// <summary>Build: the Unit is dead or has no building ability.</summary>
    CannotBuild,
    InvalidStation,
    EnemyStation,
    NotAStation,
    StationUnderConstruction,

    /// <summary>Deliver Cargo with no cargo of the Station's Good.</summary>
    NoCargo,

    /// <summary>Deliver Cargo with cargo of another Good than the Station's.</summary>
    CargoMismatch,
    StationUnreachable,

    /// <summary>Assign to Station while carrying a Good no reachable Station of the Side takes.</summary>
    NoCargoStation,
    NoReachableDeposit,
    InvalidConstructionSite,
    EnemyConstructionSite,
    AlreadyComplete,
    ConstructionSiteUnreachable,

    /// <summary>Gather Pile: no way there, or it is gone by now.</summary>
    PileUnreachable,

    /// <summary>Deliver Cargo to a building that has no room for it.</summary>
    NoRoomForCargo,
}
