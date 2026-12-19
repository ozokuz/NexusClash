namespace NexusClash.Simulation.Robots;

/// <summary>Why a Robot refused a Worker Order (Assign to Station, Deliver Cargo, Build, melee Attack); the game words each one.</summary>
public enum WorkerOrderRejection
{
    None = 0,

    /// <summary>The Robot is not a live Worker.</summary>
    NotAWorker,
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
    MatchEnded,
    InvalidTarget,
    FriendlyTarget,
    TargetNotVisible,
    TargetUnreachable,
}
