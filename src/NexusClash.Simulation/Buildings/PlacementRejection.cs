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

    /// <summary>The building needs a Claim, and its Side has no stake here.</summary>
    NeedsStake = 16,

    /// <summary>A stake costs a Claim, and all of the Side's are in use.</summary>
    NoClaimFree = 17,

    /// <summary>Somebody's stake keeps this place.</summary>
    Staked = 18,

    /// <summary>It would close the last way from one HQ to another.</summary>
    ClosesLastWay = 19,

    /// <summary>It is a Hero building, and the Match mode has no Heroes yet.</summary>
    TooEarlyForHero = 20,

    /// <summary>It costs more Credits than the Side has or may owe.</summary>
    NotEnoughCredits = 21,

    /// <summary>A Scheme keeps anybody from working on that stake or Construction site.</summary>
    PlaceHeld = 22,

    /// <summary>Rail-bed lies there. The number is that of <see cref="Orders.OrderRejection.OnRailBed"/>.</summary>
    OnRailBed = 427,

    /// <summary>Too many heaps of the Side have nothing on them. The number is that of <see cref="Orders.OrderRejection.HeapsLieEmpty"/>.</summary>
    HeapsLieEmpty = 505,

    /// <summary>It is for a higher Tier than the Side has. The number is that of <see cref="Orders.OrderRejection.NeedsTier"/>.</summary>
    NeedsTier = 600,

    /// <summary>A Weather Vane needs High ground, or no trees close by. The number is that of <see cref="Orders.OrderRejection.NeedsOpenGround"/>.</summary>
    NeedsOpenGround = 623,

    /// <summary>A Glade is there, and only a Camp stands in one. The number is that of <see cref="Orders.OrderRejection.InGlade"/>.</summary>
    InGlade = 755,

    /// <summary>A Camp stands inside an open Glade with something left to choose. The number is that of <see cref="Orders.OrderRejection.NeedsOpenGlade"/>.</summary>
    NeedsOpenGlade = 756,

    /// <summary>What wakes a Ruin goes only inside an emptied Glade of its danger, where nobody has built one yet. The number is that of <see cref="Orders.OrderRejection.NeedsEmptiedGlade"/>.</summary>
    NeedsEmptiedGlade = 792,

    /// <summary>Only an answer in a Glade teaches how to build it. The number is that of <see cref="Orders.OrderRejection.NeedsGladeLesson"/>.</summary>
    NeedsGladeLesson = 793,

    /// <summary>A technology the Side doesn't know opens it. The number is that of <see cref="Orders.OrderRejection.NeedsTechnology"/>.</summary>
    NeedsTechnology = 705,

    /// <summary>A pit goes only over a used-up Deposit of a Good it digs for, all of it under itself. The number is that of <see cref="Orders.OrderRejection.NeedsUsedUpDeposit"/>.</summary>
    NeedsUsedUpDeposit = 716,

    /// <summary>Nothing there would turn it (<see cref="Definitions.DriveRecord.Spots"/>). The number is that of <see cref="Orders.OrderRejection.NeedsDriveSpot"/>.</summary>
    NeedsDriveSpot = 717,

    /// <summary>An Observatory goes only on High ground, on a Map that has some. The number is that of <see cref="Orders.OrderRejection.NeedsHighGround"/>.</summary>
    NeedsHighGround = 727,

    /// <summary>A charge goes only beside a rock that it can blow up. The number is that of <see cref="Orders.OrderRejection.NeedsRock"/>.</summary>
    NeedsRock = 733,

    /// <summary>A hoist goes only where its front is at the edge of a Cliff, over level ground for its foot. The number is that of <see cref="Orders.OrderRejection.NeedsCliff"/>.</summary>
    NeedsCliff = 735,

    /// <summary>The end of a pipe goes only right beside a building of its Side that holds Goods. The number is that of <see cref="Orders.OrderRejection.CannotJoin"/>.</summary>
    NeedsHost = 736,

    /// <summary>It is for a neutral people that doesn't live here. The number is that of <see cref="Orders.OrderRejection.NeedsPeople"/>.</summary>
    NeedsPeople = 830,

    /// <summary>Pieces of a fill have to go for it, and as far as the Side knows nobody can get to any of them. The number is that of <see cref="Orders.OrderRejection.NoWayThere"/>.</summary>
    NoWayThere = 847,

    /// <summary>In this world it stands only on ground that something keeps free for it. The number is that of <see cref="Orders.OrderRejection.NeedsItsGround"/>.</summary>
    NeedsItsGround = 851,

    /// <summary>Something is about to come down there. The number is that of <see cref="Orders.OrderRejection.RingThere"/>.</summary>
    RingThere = 852,

    /// <summary>The ground there is closed nearly always. The number is that of <see cref="Orders.OrderRejection.GroundClosed"/>.</summary>
    GroundClosed = 857,

    /// <summary>The island has too little left that holds it up (<see cref="Definitions.KeelRecord"/>). The number is that of <see cref="Orders.OrderRejection.IslandLeans"/>.</summary>
    IslandLeans = 880,

    /// <summary>An HQ never goes on an island that can fall. The number is that of <see cref="Orders.OrderRejection.HqNeedsFirmGround"/>.</summary>
    HqNeedsFirmGround = 881,
}
