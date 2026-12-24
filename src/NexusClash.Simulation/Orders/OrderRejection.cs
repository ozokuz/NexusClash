namespace NexusClash.Simulation.Orders;

/// <summary>Why the match refused an order, or some of its Robots did. The numeric values travel over LAN: append only.</summary>
public enum OrderRejection : byte
{
    None = 0,

    // Every order.
    MatchEnded = 1,
    SideDefeated = 2,

    /// <summary>A Robot or building of the order belongs to another Side than the issuer.</summary>
    NotOwned = 3,
    NoRobots = 4,
    InvalidOrder = 5,

    // Targets.
    InvalidTarget = 10,
    FriendlyTarget = 11,
    TargetNotVisible = 12,
    TargetUnreachable = 13,
    DestinationUnreachable = 14,

    // Abilities a Robot lacks (20 and 21 were "not a Worker" and "not a Combat robot").

    /// <summary>Assign to Station or Deliver Cargo to a Robot that can't gather.</summary>
    CannotGather = 22,

    /// <summary>Assign to Station to a Robot that gathers, but not that Station's Good.</summary>
    CannotGatherGood = 23,

    /// <summary>Build to a Robot that can't build.</summary>
    CannotBuild = 24,

    /// <summary>Attack to a Robot without a weapon.</summary>
    CannotAttack = 25,

    /// <summary>Rearm or Auto-rearm to a Robot without a Magazine.</summary>
    CannotRearm = 26,

    // Worker Orders.
    NotAStation = 30,
    StationUnderConstruction = 31,
    NoCargo = 32,
    CargoMismatch = 33,
    StationUnreachable = 34,
    NoCargoStation = 35,
    NoReachableDeposit = 36,
    InvalidConstructionSite = 37,
    AlreadyComplete = 38,
    ConstructionSiteUnreachable = 39,

    // Combat Orders.
    MagazineEmpty = 50,
    MagazineFull = 51,
    NotAMunitionsFactory = 52,
    MunitionsFactoryUnderConstruction = 53,
    MunitionsFactoryUnreachable = 54,
    NoReachableMunitionsFactory = 55,

    // The Order queue.
    NotQueueable = 60,
    AfterLoopingOrder = 61,

    // Placement (same order as PlacementRejection).
    InvalidBuildingType = 71,
    OutOfBounds = 72,
    BlockedByRobot = 73,
    BlockedByBuilding = 74,
    BlockedByDeposit = 75,
    BlockedByObstacle = 76,
    UnbuildableGround = 77,
    NotAffordable = 78,
    InFogOfWar = 79,
    NearRamp = 80,
    BuildingLimitReached = 81,

    /// <summary>The Side's Faction does not have this building.</summary>
    BuildingNotInFaction = 83,

    // Factories.
    NotAFactory = 90,
    NotARobotFactory = 91,
    NotOperational = 92,
    InvalidRobotType = 93,
    InvalidWaitingIndex = 94,
    AlreadySet = 95,
    /// <summary>The Robot Factory already has as many Robots waiting as the match rules allow.</summary>
    QueueFull = 96,

    /// <summary>This Robot Factory does not manufacture this Robot.</summary>
    RobotNotProducedHere = 97,

    // Removal.
    AlreadyDeconstructing = 100,
    NotDeconstructing = 101,
    UnderAttack = 102,
    HqNeedsAnotherHq = 103,
    CannotDemolishHq = 104,

    // Debug orders.
    NoSpawnRoom = 110,
}
