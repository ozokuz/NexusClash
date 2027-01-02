using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Orders;

/// <summary>The <see cref="OrderRejection"/> for each reason a part of the match gives for refusing an order.</summary>
public static class OrderRejections
{
    public static OrderRejection From(WorkerOrderRejection rejection) => rejection switch
    {
        WorkerOrderRejection.None => OrderRejection.None,
        WorkerOrderRejection.CannotGather => OrderRejection.CannotGather,
        WorkerOrderRejection.CannotGatherGood => OrderRejection.CannotGatherGood,
        WorkerOrderRejection.CannotBuild => OrderRejection.CannotBuild,
        WorkerOrderRejection.InvalidStation or WorkerOrderRejection.NotAStation => OrderRejection.NotAStation,
        WorkerOrderRejection.EnemyStation or WorkerOrderRejection.EnemyConstructionSite => OrderRejection.NotOwned,
        WorkerOrderRejection.StationUnderConstruction => OrderRejection.StationUnderConstruction,
        WorkerOrderRejection.NoCargo => OrderRejection.NoCargo,
        WorkerOrderRejection.CargoMismatch => OrderRejection.CargoMismatch,
        WorkerOrderRejection.StationUnreachable => OrderRejection.StationUnreachable,
        WorkerOrderRejection.NoCargoStation => OrderRejection.NoCargoStation,
        WorkerOrderRejection.NoReachableDeposit => OrderRejection.NoReachableDeposit,
        WorkerOrderRejection.InvalidConstructionSite => OrderRejection.InvalidConstructionSite,
        WorkerOrderRejection.AlreadyComplete => OrderRejection.AlreadyComplete,
        WorkerOrderRejection.ConstructionSiteUnreachable => OrderRejection.ConstructionSiteUnreachable,
        WorkerOrderRejection.NoRoomForCargo => OrderRejection.NoRoomForCargo,
        WorkerOrderRejection.PileUnreachable => OrderRejection.TargetUnreachable,
        _ => OrderRejection.InvalidOrder,
    };

    public static OrderRejection From(CombatOrderRejection rejection) => rejection switch
    {
        CombatOrderRejection.None => OrderRejection.None,
        CombatOrderRejection.CannotAttack => OrderRejection.CannotAttack,
        CombatOrderRejection.CannotRearm => OrderRejection.CannotRearm,
        CombatOrderRejection.MatchEnded => OrderRejection.MatchEnded,
        CombatOrderRejection.InvalidTarget => OrderRejection.InvalidTarget,
        CombatOrderRejection.FriendlyTarget => OrderRejection.FriendlyTarget,
        CombatOrderRejection.TargetNotVisible => OrderRejection.TargetNotVisible,
        CombatOrderRejection.TargetUnreachable => OrderRejection.TargetUnreachable,
        CombatOrderRejection.MagazineEmpty => OrderRejection.MagazineEmpty,
        CombatOrderRejection.MagazineFull => OrderRejection.MagazineFull,
        CombatOrderRejection.NotAMunitionsFactory => OrderRejection.NotAMunitionsFactory,
        CombatOrderRejection.EnemyMunitionsFactory => OrderRejection.NotOwned,
        CombatOrderRejection.MunitionsFactoryUnderConstruction => OrderRejection.MunitionsFactoryUnderConstruction,
        CombatOrderRejection.MunitionsFactoryUnreachable => OrderRejection.MunitionsFactoryUnreachable,
        CombatOrderRejection.Challenged => OrderRejection.Challenged,
        CombatOrderRejection.PackFull => OrderRejection.PackFull,
        CombatOrderRejection.NoSupplyInReach => OrderRejection.NoSupplyInReach,
        CombatOrderRejection.NoSupplyThere => OrderRejection.NoSupplyThere,
        CombatOrderRejection.Drumming => OrderRejection.Drumming,
        CombatOrderRejection.NoReachableMunitionsFactory => OrderRejection.NoReachableMunitionsFactory,
        _ => OrderRejection.InvalidOrder,
    };

    public static OrderRejection From(QueueRejection rejection) => rejection switch
    {
        QueueRejection.None => OrderRejection.None,
        QueueRejection.AfterLoopingOrder => OrderRejection.AfterLoopingOrder,
        QueueRejection.CannotCarry => OrderRejection.CannotCarry,
        QueueRejection.CannotGather => OrderRejection.CannotGather,
        QueueRejection.CannotBuild => OrderRejection.CannotBuild,
        QueueRejection.CannotAttack => OrderRejection.CannotAttack,
        QueueRejection.Drumming => OrderRejection.Drumming,
        QueueRejection.CannotRearm => OrderRejection.CannotRearm,
        QueueRejection.NotAStation => OrderRejection.NotAStation,
        QueueRejection.CannotGatherGood => OrderRejection.CannotGatherGood,
        QueueRejection.NotAMunitionsFactory => OrderRejection.NotAMunitionsFactory,
        QueueRejection.CannotCrew => OrderRejection.CannotCrew,
        QueueRejection.CannotSteal => OrderRejection.CannotSteal,
        QueueRejection.CannotRetrain => OrderRejection.CannotRetrain,
        _ => OrderRejection.NotQueueable,
    };

    /// <summary>What an Order that <paramref name="permission"/> doesn't allow is refused with.</summary>
    public static OrderRejection Of(Permission permission) => permission.Lock switch
    {
        LockReason.None => OrderRejection.None,
        LockReason.NeedsTier => OrderRejection.NeedsTier,
        LockReason.NeedsTechnology => OrderRejection.NeedsTechnology,
        LockReason.NeedsGlade => OrderRejection.NeedsGladeLesson,
        _ => OrderRejection.BuildingNotInFaction,
    };

    public static OrderRejection From(PlacementRejection rejection) => rejection switch
    {
        PlacementRejection.None => OrderRejection.None,
        PlacementRejection.MatchEnded => OrderRejection.MatchEnded,
        PlacementRejection.InsufficientResources => OrderRejection.NotAffordable,
        PlacementRejection.TooEarlyForHero => OrderRejection.TooEarlyForHero,
        PlacementRejection.NotEnoughCredits => OrderRejection.NotEnoughCredits,
        PlacementRejection.PlaceHeld => OrderRejection.PlaceHeld,
        PlacementRejection.OnRailBed => OrderRejection.OnRailBed,
        PlacementRejection.HeapsLieEmpty => OrderRejection.HeapsLieEmpty,
        PlacementRejection.NeedsTier => OrderRejection.NeedsTier,
        PlacementRejection.NeedsTechnology => OrderRejection.NeedsTechnology,
        PlacementRejection.NeedsEmptiedGlade => OrderRejection.NeedsEmptiedGlade,
        PlacementRejection.NeedsGladeLesson => OrderRejection.NeedsGladeLesson,
        PlacementRejection.NeedsUsedUpDeposit => OrderRejection.NeedsUsedUpDeposit,
        PlacementRejection.NeedsDriveSpot => OrderRejection.NeedsDriveSpot,
        PlacementRejection.NeedsHighGround => OrderRejection.NeedsHighGround,
        PlacementRejection.NeedsRock => OrderRejection.NeedsRock,
        PlacementRejection.NoWayThere => OrderRejection.NoWayThere,
        PlacementRejection.NeedsCliff => OrderRejection.NeedsCliff,
        PlacementRejection.NeedsHost => OrderRejection.CannotJoin,
        PlacementRejection.NeedsOpenGround => OrderRejection.NeedsOpenGround,
        PlacementRejection.NeedsItsGround => OrderRejection.NeedsItsGround,
        PlacementRejection.RingThere => OrderRejection.RingThere,
        PlacementRejection.GroundClosed => OrderRejection.GroundClosed,
        PlacementRejection.IslandLeans => OrderRejection.IslandLeans,
        PlacementRejection.HqNeedsFirmGround => OrderRejection.HqNeedsFirmGround,
        _ => (OrderRejection)(70 + (int)rejection),
    };

    /// <summary>The placement reason behind <paramref name="rejection"/>, for the placement UI; <see cref="PlacementRejection.None"/> when it is none.</summary>
    public static PlacementRejection ToPlacement(OrderRejection rejection) => rejection switch
    {
        OrderRejection.MatchEnded => PlacementRejection.MatchEnded,
        OrderRejection.NotAffordable => PlacementRejection.InsufficientResources,
        OrderRejection.TooEarlyForHero => PlacementRejection.TooEarlyForHero,
        OrderRejection.NotEnoughCredits => PlacementRejection.NotEnoughCredits,
        OrderRejection.PlaceHeld => PlacementRejection.PlaceHeld,
        OrderRejection.OnRailBed => PlacementRejection.OnRailBed,
        OrderRejection.HeapsLieEmpty => PlacementRejection.HeapsLieEmpty,
        OrderRejection.NeedsTier => PlacementRejection.NeedsTier,
        OrderRejection.NeedsTechnology => PlacementRejection.NeedsTechnology,
        OrderRejection.NeedsEmptiedGlade => PlacementRejection.NeedsEmptiedGlade,
        OrderRejection.NeedsGladeLesson => PlacementRejection.NeedsGladeLesson,
        OrderRejection.NeedsUsedUpDeposit => PlacementRejection.NeedsUsedUpDeposit,
        OrderRejection.NeedsDriveSpot => PlacementRejection.NeedsDriveSpot,
        OrderRejection.NeedsHighGround => PlacementRejection.NeedsHighGround,
        OrderRejection.NeedsRock => PlacementRejection.NeedsRock,
        OrderRejection.NoWayThere => PlacementRejection.NoWayThere,
        OrderRejection.NeedsCliff => PlacementRejection.NeedsCliff,
        OrderRejection.CannotJoin => PlacementRejection.NeedsHost,
        OrderRejection.NeedsOpenGround => PlacementRejection.NeedsOpenGround,
        OrderRejection.NeedsItsGround => PlacementRejection.NeedsItsGround,
        OrderRejection.RingThere => PlacementRejection.RingThere,
        OrderRejection.GroundClosed => PlacementRejection.GroundClosed,
        OrderRejection.IslandLeans => PlacementRejection.IslandLeans,
        OrderRejection.HqNeedsFirmGround => PlacementRejection.HqNeedsFirmGround,
        OrderRejection.BuildingNotInFaction => PlacementRejection.NotInFaction,
        OrderRejection.OtherHeroAlive => PlacementRejection.OtherHeroAlive,
        OrderRejection.DepositNotCovered or OrderRejection.NeedsStake or OrderRejection.NoClaimFree or OrderRejection.Staked or OrderRejection.ClosesLastWay
            or >= OrderRejection.InvalidBuildingType and <= OrderRejection.BuildingLimitReached => (PlacementRejection)((int)rejection - 70),
        _ => PlacementRejection.None,
    };
}
