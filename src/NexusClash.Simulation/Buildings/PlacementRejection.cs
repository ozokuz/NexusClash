namespace NexusClash.Simulation.Buildings;

/// <summary>Why a building placement was refused; <see cref="None"/> when it was accepted. The numeric values travel over LAN.</summary>
public enum PlacementRejection
{
    None = 0,
    InvalidBuildingType = 1,
    OutOfBounds = 2,
    BlockedByUnit = 3,
    BlockedByBuilding = 4,
    BlockedByDeposit = 5,
    BlockedByObstacle = 6,
    UnbuildableGround = 7,
    InsufficientResources = 8,
    InFogOfWar = 9,
    NearRamp = 10,
    BuildingLimitReached = 11,
    MatchEnded = 12,

    /// <summary>The Side's Faction does not have this building.</summary>
    NotInFaction = 13,

    /// <summary>It is a Hero building, and another Hero of the Side than that building's is alive.</summary>
    OtherHeroAlive = 14,

    /// <summary>The building may stand on that Deposit, but only with all of it under itself.</summary>
    DepositNotCovered = 15,
}
