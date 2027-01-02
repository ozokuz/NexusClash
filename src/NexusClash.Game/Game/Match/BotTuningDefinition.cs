using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored tuning values for the Bot.</summary>
[GlobalClass]
public sealed partial class BotTuningDefinition : Resource
{
    [Export] public int ReserveCount { get; set; }
    [Export] public int AttackLaunchCount { get; set; }
    [Export] public int FallbackLaunchCount { get; set; }
    [Export] public float FallbackWaitSeconds { get; set; }
    [Export] public float DecisionInterval { get; set; }
    [Export] public float HqDefenseRadius { get; set; }
    [Export] public float LocalThreatRadius { get; set; }
    [Export] public float RouteTargetRadius { get; set; }
    [Export] public float ThreatClearGraceSeconds { get; set; }
    [Export] public float RallyDistanceFromHq { get; set; }
    [Export] public float RallyArrivalTolerance { get; set; }
    [Export] public float RegroupRadius { get; set; }
    [Export] public float PreferredBuildingSeparation { get; set; }
    [Export] public float PlacementThreatRadius { get; set; }
    [Export] public float MaxBuildDetourFactor { get; set; }
    [Export] public int MinDonorStationWorkers { get; set; }
    [Export] public int OpeningDesiredWorkersMin { get; set; }
    [Export] public int PostOpeningDesiredWorkersMin { get; set; }
    [Export] public int MaxDesiredWorkers { get; set; }
    [Export] public float WaveRetargetDistance { get; set; }
    [Export] public int SecondHqMinWorkers { get; set; }
    [Export] public float SecondHqMinDistance { get; set; }
    [Export] public int SecondHqRingCount { get; set; }
    [Export] public float SecondHqRingStep { get; set; }
    [Export] public float WaveStoppingDistance { get; set; }
    [Export] public float HeroRetreatHpShare { get; set; }
    [Export] public float HeroReviveStockFactor { get; set; }
    [Export] public float HeroEngageRadius { get; set; }
    [Export] public float HeroLeashRadius { get; set; }
    [Export] public int HeroClusterSize { get; set; }
    [Export] public float HeroHealedHpShare { get; set; }
    [Export] public float HeroFollowStoppingDistance { get; set; }
    [Export] public float HeroUnderFireSeconds { get; set; }
    [Export] public int HeroUnitsToSpeedUp { get; set; }
    [Export] public int HeroUnitsToHelp { get; set; }
    [Export] public int HeroEnemiesOnALine { get; set; }
    [Export] public int HeroLineStockFactor { get; set; }
    [Export] public float HeroHurtBuildingShare { get; set; }
    [Export] public float HeroSiteWorkLeft { get; set; }
    [Export] public int HeroBuildingsToCrank { get; set; }
    [Export] public int HeroBuildingsToTax { get; set; }
    [Export] public float HeroTravelMaxSeconds { get; set; }
    [Export] public float HeroTravellerRadius { get; set; }
    [Export] public int PileWorkers { get; set; }
    [Export] public float PileMaxDistance { get; set; }
    [Export] public float DepositSiteMaxDistance { get; set; }
    [Export] public float DepositScoutSeconds { get; set; }
    [Export] public float SlowAllInAfterSeconds { get; set; }
    [Export] public float CrankStartHpShare { get; set; }
    [Export] public float CrankStopHpShare { get; set; }
    [Export] public int FightersPerHelper { get; set; }
    [Export] public float OathMinChance { get; set; }
    [Export] public float OathChanceDone { get; set; }
    [Export] public float OathChanceLikely { get; set; }
    [Export] public float OathChanceEven { get; set; }
    [Export] public float OathChanceUnlikely { get; set; }
    [Export] public float OathChanceStep { get; set; }
    [Export] public float OathChancePart { get; set; }
    [Export] public float OathChangeLag { get; set; }
    [Export] public int OathWorkersMin { get; set; }
    [Export] public int OathBuildingsMax { get; set; }
    [Export] public float OathGroundShare { get; set; }
    [Export] public int HoardAttackLevel { get; set; }
    [Export] public float HoardMaxWaitSeconds { get; set; }
    [Export] public int HoardWorkersMin { get; set; }
    [Export] public float ThiefDangerRadius { get; set; }
    [Export] public float ThiefWarySeconds { get; set; }
    [Export] public float ThiefPatienceSeconds { get; set; }
    [Export] public float ThiefScoutRadius { get; set; }
    [Export] public int ThiefHunters { get; set; }
    [Export] public float ThiefHuntRadius { get; set; }

    [Export] public float NeighbourWalkPenalty { get; set; }
    [Export] public int NeighbourOpenSpots { get; set; }
    [Export] public int NeighbourSitesTried { get; set; }
    [Export] public int NeedStaffingMargin { get; set; }
    [Export] public int BillCarriers { get; set; }
    [Export] public int EatersPerGatherer { get; set; }
    [Export] public float StormBellSeconds { get; set; }
    [Export] public float StormShelterSeconds { get; set; }
    [Export] public int StationsBeforeFuel { get; set; }
    [Export] public int FuelPerFire { get; set; }
    [Export] public float PropWithinMeters { get; set; }
    [Export] public int OfferStockFactor { get; set; }
    [Export] public int HelpWorkers { get; set; }
    [Export] public int WorkersPerHelper { get; set; }
    [Export] public int HelpLoadsToSpare { get; set; }

    /// <summary>With meals for less than this many times the warning time (<see cref="PeopleRecord.LowFoodSeconds"/>) in store the Bot looks for more: it takes a while until more comes in.</summary>
    [Export] public int FoodWarnings { get; set; }

    /// <summary>With what is used on its Units in store for less than this share of them, the Bot has more made.</summary>
    [Export] public float CareLowShare { get; set; }

    /// <summary>What share of the room in its HQ the Bot fills with what a factory makes when it makes nothing for its Units.</summary>
    [Export] public float CareHqShare { get; set; }

    /// <summary>How long a Worker walks without getting anywhere before the Bot sends it back, in seconds.</summary>
    [Export] public float JamSeconds { get; set; }

    /// <summary>How many Construction sites the Bot has at most where Goods have to be brought to them: at more of them builders wait for what nobody carries.</summary>
    [Export] public int SitesAtOnce { get; set; }
    [Export] public int SupplyStock { get; set; }
    [Export] public int PlannedStock { get; set; }

    /// <summary>How long a Bot reckons with a force that made a wave turn back.</summary>
    [Export] public float MetStrengthSeconds { get; set; }

    /// <summary>How much of its Good among the pieces of a fill in its reach makes a Station as good as it gets.</summary>
    [Export] public float FillStationGoods { get; set; }

    /// <summary>How many metres further from its HQ the Bot puts a Station for that, instead of one with next to nothing in reach.</summary>
    [Export] public float FillStationMeters { get; set; }

    /// <summary>How much a metre from the HQ to such a Station counts where its Goods have to be brought home; 1 elsewhere.</summary>
    [Export] public float FillStationHaulWeight { get; set; }

    /// <summary>How many Workers the Bot sends to cut a way through a fill at most.</summary>
    [Export] public int WayCutters { get; set; }

    /// <summary>How many Workers the Bot has take apart Deposits that came, such as wrecks, at most.</summary>
    [Export] public int WreckWorkers { get; set; }

    /// <summary>How many Goods a Worker has to bring home from one in a minute, with all its ways, for a Bot that fights to send it.</summary>
    [Export] public float WreckGoodsPerMinute { get; set; }

    /// <summary>How far from its HQ it sends Workers to one at most, in metres on foot.</summary>
    [Export] public float WreckMaxDistance { get; set; }

    /// <summary>How long one Worker may take for a way to a Deposit that is closed in for the Bot to cut it, in seconds. To an enemy it cuts any way.</summary>
    [Export] public float DepositWayMaxSeconds { get; set; }

    public BotTuningValues ToValues()
    {
        return new BotTuningValues
        {
            ReserveCount = ReserveCount,
            AttackLaunchCount = AttackLaunchCount,
            FallbackLaunchCount = FallbackLaunchCount,
            FallbackWaitSeconds = FallbackWaitSeconds,
            DecisionInterval = DecisionInterval,
            HqDefenseRadius = HqDefenseRadius,
            LocalThreatRadius = LocalThreatRadius,
            RouteTargetRadius = RouteTargetRadius,
            ThreatClearGraceSeconds = ThreatClearGraceSeconds,
            RallyDistanceFromHq = RallyDistanceFromHq,
            RallyArrivalTolerance = RallyArrivalTolerance,
            RegroupRadius = RegroupRadius,
            PreferredBuildingSeparation = PreferredBuildingSeparation,
            PlacementThreatRadius = PlacementThreatRadius,
            MaxBuildDetourFactor = MaxBuildDetourFactor,
            MinDonorStationWorkers = MinDonorStationWorkers,
            OpeningDesiredWorkersMin = OpeningDesiredWorkersMin,
            PostOpeningDesiredWorkersMin = PostOpeningDesiredWorkersMin,
            MaxDesiredWorkers = MaxDesiredWorkers,
            WaveRetargetDistance = WaveRetargetDistance,
            SecondHqMinWorkers = SecondHqMinWorkers,
            SecondHqMinDistance = SecondHqMinDistance,
            SecondHqRingCount = SecondHqRingCount,
            SecondHqRingStep = SecondHqRingStep,
            WaveStoppingDistance = WaveStoppingDistance,
            HeroRetreatHpShare = HeroRetreatHpShare,
            HeroReviveStockFactor = HeroReviveStockFactor,
            HeroEngageRadius = HeroEngageRadius,
            HeroLeashRadius = HeroLeashRadius,
            HeroClusterSize = HeroClusterSize,
            HeroHealedHpShare = HeroHealedHpShare,
            HeroFollowStoppingDistance = HeroFollowStoppingDistance,
            HeroUnderFireSeconds = HeroUnderFireSeconds,
            HeroUnitsToSpeedUp = HeroUnitsToSpeedUp,
            HeroUnitsToHelp = HeroUnitsToHelp,
            HeroEnemiesOnALine = HeroEnemiesOnALine,
            HeroLineStockFactor = HeroLineStockFactor,
            HeroHurtBuildingShare = HeroHurtBuildingShare,
            HeroSiteWorkLeft = HeroSiteWorkLeft,
            HeroBuildingsToCrank = HeroBuildingsToCrank,
            HeroBuildingsToTax = HeroBuildingsToTax,
            HeroTravelMaxSeconds = HeroTravelMaxSeconds,
            HeroTravellerRadius = HeroTravellerRadius,
            PileWorkers = PileWorkers,
            PileMaxDistance = PileMaxDistance,
            DepositSiteMaxDistance = DepositSiteMaxDistance,
            DepositScoutSeconds = DepositScoutSeconds,
            SlowAllInAfterSeconds = SlowAllInAfterSeconds,
            CrankStartHpShare = CrankStartHpShare,
            CrankStopHpShare = CrankStopHpShare,
            FightersPerHelper = FightersPerHelper,
            OathMinChance = OathMinChance,
            OathChanceDone = OathChanceDone,
            OathChanceLikely = OathChanceLikely,
            OathChanceEven = OathChanceEven,
            OathChanceUnlikely = OathChanceUnlikely,
            OathChanceStep = OathChanceStep,
            OathChancePart = OathChancePart,
            OathChangeLag = OathChangeLag,
            OathWorkersMin = OathWorkersMin,
            OathBuildingsMax = OathBuildingsMax,
            OathGroundShare = OathGroundShare,
            HoardAttackLevel = HoardAttackLevel,
            HoardMaxWaitSeconds = HoardMaxWaitSeconds,
            HoardWorkersMin = HoardWorkersMin,
            ThiefDangerRadius = ThiefDangerRadius,
            ThiefWarySeconds = ThiefWarySeconds,
            ThiefPatienceSeconds = ThiefPatienceSeconds,
            ThiefScoutRadius = ThiefScoutRadius,
            ThiefHunters = ThiefHunters,
            ThiefHuntRadius = ThiefHuntRadius,
            NeighbourWalkPenalty = NeighbourWalkPenalty,
            NeighbourOpenSpots = NeighbourOpenSpots,
            NeighbourSitesTried = NeighbourSitesTried,
            NeedStaffingMargin = NeedStaffingMargin,
            BillCarriers = BillCarriers,
            EatersPerGatherer = EatersPerGatherer,
            StormBellSeconds = StormBellSeconds,
            StormShelterSeconds = StormShelterSeconds,
            StationsBeforeFuel = StationsBeforeFuel,
            FuelPerFire = FuelPerFire,
            PropWithinMeters = PropWithinMeters,
            OfferStockFactor = OfferStockFactor,
            HelpWorkers = HelpWorkers,
            WorkersPerHelper = WorkersPerHelper,
            HelpLoadsToSpare = HelpLoadsToSpare,
            FoodWarnings = FoodWarnings,
            CareLowShare = CareLowShare,
            CareHqShare = CareHqShare,
            JamSeconds = JamSeconds,
            SitesAtOnce = SitesAtOnce,
            SupplyStock = SupplyStock,
            PlannedStock = PlannedStock,
            MetStrengthSeconds = MetStrengthSeconds,
            FillStationGoods = FillStationGoods,
            FillStationMeters = FillStationMeters,
            FillStationHaulWeight = FillStationHaulWeight,
            WayCutters = WayCutters,
            WreckWorkers = WreckWorkers,
            WreckGoodsPerMinute = WreckGoodsPerMinute,
            WreckMaxDistance = WreckMaxDistance,
            DepositWayMaxSeconds = DepositWayMaxSeconds,
        };
    }

    public BotTuningRecord ToRecord() => new()
    {
        ReserveCount = ReserveCount,
        AttackLaunchCount = AttackLaunchCount,
        FallbackLaunchCount = FallbackLaunchCount,
        FallbackWaitSeconds = FallbackWaitSeconds,
        DecisionInterval = DecisionInterval,
        HqDefenseRadius = HqDefenseRadius,
        LocalThreatRadius = LocalThreatRadius,
        RouteTargetRadius = RouteTargetRadius,
        ThreatClearGraceSeconds = ThreatClearGraceSeconds,
        RallyDistanceFromHq = RallyDistanceFromHq,
        RallyArrivalTolerance = RallyArrivalTolerance,
        RegroupRadius = RegroupRadius,
        PreferredBuildingSeparation = PreferredBuildingSeparation,
        PlacementThreatRadius = PlacementThreatRadius,
        MaxBuildDetourFactor = MaxBuildDetourFactor,
        MinDonorStationWorkers = MinDonorStationWorkers,
        OpeningDesiredWorkersMin = OpeningDesiredWorkersMin,
        PostOpeningDesiredWorkersMin = PostOpeningDesiredWorkersMin,
        MaxDesiredWorkers = MaxDesiredWorkers,
        WaveRetargetDistance = WaveRetargetDistance,
        SecondHqMinWorkers = SecondHqMinWorkers,
        SecondHqMinDistance = SecondHqMinDistance,
        SecondHqRingCount = SecondHqRingCount,
        SecondHqRingStep = SecondHqRingStep,
        WaveStoppingDistance = WaveStoppingDistance,
        HeroRetreatHpShare = HeroRetreatHpShare,
        HeroReviveStockFactor = HeroReviveStockFactor,
        HeroEngageRadius = HeroEngageRadius,
        HeroLeashRadius = HeroLeashRadius,
        HeroClusterSize = HeroClusterSize,
        HeroHealedHpShare = HeroHealedHpShare,
        HeroFollowStoppingDistance = HeroFollowStoppingDistance,
        HeroUnderFireSeconds = HeroUnderFireSeconds,
        HeroUnitsToSpeedUp = HeroUnitsToSpeedUp,
        HeroUnitsToHelp = HeroUnitsToHelp,
        HeroEnemiesOnALine = HeroEnemiesOnALine,
        HeroLineStockFactor = HeroLineStockFactor,
        HeroHurtBuildingShare = HeroHurtBuildingShare,
        HeroSiteWorkLeft = HeroSiteWorkLeft,
        HeroBuildingsToCrank = HeroBuildingsToCrank,
        HeroBuildingsToTax = HeroBuildingsToTax,
        HeroTravelMaxSeconds = HeroTravelMaxSeconds,
        HeroTravellerRadius = HeroTravellerRadius,
        PileWorkers = PileWorkers,
        PileMaxDistance = PileMaxDistance,
        DepositSiteMaxDistance = DepositSiteMaxDistance,
        DepositScoutSeconds = DepositScoutSeconds,
        SlowAllInAfterSeconds = SlowAllInAfterSeconds,
        CrankStartHpShare = CrankStartHpShare,
        CrankStopHpShare = CrankStopHpShare,
        FightersPerHelper = FightersPerHelper,
        OathMinChance = OathMinChance,
        OathChanceDone = OathChanceDone,
        OathChanceLikely = OathChanceLikely,
        OathChanceEven = OathChanceEven,
        OathChanceUnlikely = OathChanceUnlikely,
        OathChanceStep = OathChanceStep,
        OathChancePart = OathChancePart,
        OathChangeLag = OathChangeLag,
        OathWorkersMin = OathWorkersMin,
        OathBuildingsMax = OathBuildingsMax,
        OathGroundShare = OathGroundShare,
        HoardAttackLevel = HoardAttackLevel,
        HoardMaxWaitSeconds = HoardMaxWaitSeconds,
        HoardWorkersMin = HoardWorkersMin,
        ThiefDangerRadius = ThiefDangerRadius,
        ThiefWarySeconds = ThiefWarySeconds,
        ThiefPatienceSeconds = ThiefPatienceSeconds,
        ThiefScoutRadius = ThiefScoutRadius,
        ThiefHunters = ThiefHunters,
        ThiefHuntRadius = ThiefHuntRadius,
        NeighbourWalkPenalty = NeighbourWalkPenalty,
        NeighbourOpenSpots = NeighbourOpenSpots,
        NeighbourSitesTried = NeighbourSitesTried,
        NeedStaffingMargin = NeedStaffingMargin,
        BillCarriers = BillCarriers,
        EatersPerGatherer = EatersPerGatherer,
        StormBellSeconds = StormBellSeconds,
        StormShelterSeconds = StormShelterSeconds,
        StationsBeforeFuel = StationsBeforeFuel,
        FuelPerFire = FuelPerFire,
        PropWithinMeters = PropWithinMeters,
        OfferStockFactor = OfferStockFactor,
        HelpWorkers = HelpWorkers,
        WorkersPerHelper = WorkersPerHelper,
        HelpLoadsToSpare = HelpLoadsToSpare,
        FoodWarnings = FoodWarnings,
        CareLowShare = CareLowShare,
        CareHqShare = CareHqShare,
        JamSeconds = JamSeconds,
        SitesAtOnce = SitesAtOnce,
        SupplyStock = SupplyStock,
        PlannedStock = PlannedStock,
        MetStrengthSeconds = MetStrengthSeconds,
        FillStationGoods = FillStationGoods,
        FillStationMeters = FillStationMeters,
        FillStationHaulWeight = FillStationHaulWeight,
        WayCutters = WayCutters,
        WreckWorkers = WreckWorkers,
        WreckGoodsPerMinute = WreckGoodsPerMinute,
        WreckMaxDistance = WreckMaxDistance,
        DepositWayMaxSeconds = DepositWayMaxSeconds,
    };
}
