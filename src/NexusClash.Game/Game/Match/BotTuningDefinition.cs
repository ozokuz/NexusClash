using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Plain C# mutable copy of Bot tuning values for isolated per-match runtime use.</summary>
public sealed class BotTuningValues
{
    public int ReserveCount { get; set; }
    public int AttackLaunchCount { get; set; }
    public int FallbackLaunchCount { get; set; }
    public float FallbackWaitSeconds { get; set; }
    public float DecisionInterval { get; set; }
    public float HqDefenseRadius { get; set; }
    public float LocalThreatRadius { get; set; }
    public float RouteTargetRadius { get; set; }
    public float ThreatClearGraceSeconds { get; set; }
    public float RallyDistanceFromHq { get; set; }
    public float RallyArrivalTolerance { get; set; }
    public float RegroupRadius { get; set; }
    public float PreferredBuildingSeparation { get; set; }
    public float PlacementThreatRadius { get; set; }

    /// <summary>A building site near the HQ is skipped when the walk to it is longer than this many times the straight line.</summary>
    public float MaxBuildDetourFactor { get; set; }
    public int MinDonorStationWorkers { get; set; }
    public int OpeningDesiredWorkersMin { get; set; }
    public int PostOpeningDesiredWorkersMin { get; set; }
    public int MaxDesiredWorkers { get; set; }

    /// <summary>A wave already Attack-moving to within this many meters of its target's position keeps its Order.</summary>
    public float WaveRetargetDistance { get; set; }

    /// <summary>Live Workers the Bot needs, with its opening done and its Reserve full, before it builds a second HQ.</summary>
    public int SecondHqMinWorkers { get; set; }

    /// <summary>The nearest a second HQ may stand to the Bot's starting HQ, in meters.</summary>
    public float SecondHqMinDistance { get; set; }

    /// <summary>How many rings of candidate spots, from <see cref="SecondHqMinDistance"/> outwards, the Bot tries for a second HQ.</summary>
    public int SecondHqRingCount { get; set; }

    /// <summary>Meters between those rings.</summary>
    public float SecondHqRingStep { get; set; }

    /// <summary>How close to its Attack-move point a wave's Combat units stop, in meters.</summary>
    public float WaveStoppingDistance { get; set; }

    /// <summary>The share of its HP below which the Bot's Hero leaves the fight to heal.</summary>
    public float HeroRetreatHpShare { get; set; }

    /// <summary>How many times its revive cost the Stockpile must hold before the Bot pays for its Hero.</summary>
    public float HeroReviveStockFactor { get; set; }

    /// <summary>How near an enemy that fights must be for the Hero to count as in a fight, in meters.</summary>
    public float HeroEngageRadius { get; set; }

    /// <summary>How far from the middle of its attack group the Hero goes, in meters.</summary>
    public float HeroLeashRadius { get; set; }

    /// <summary>How many enemies close together are worth an ability that hits an area.</summary>
    public int HeroClusterSize { get; set; }

    /// <summary>The share of its HP a Hero that heals without a Hero building goes back to the fight with.</summary>
    public float HeroHealedHpShare { get; set; }

    /// <summary>How close to the point it goes to the Hero stops, in meters.</summary>
    public float HeroFollowStoppingDistance { get; set; }

    /// <summary>How lately something must have been hit to count as under fire, in seconds.</summary>
    public float HeroUnderFireSeconds { get; set; }

    /// <summary>How many Units around the Hero make speeding them up worth it.</summary>
    public int HeroUnitsToSpeedUp { get; set; }

    /// <summary>How many Units around the Hero make shielding them or calling them to help worth it.</summary>
    public int HeroUnitsToHelp { get; set; }

    /// <summary>How many enemies on one line make hitting them all worth it.</summary>
    public int HeroEnemiesOnALine { get; set; }

    /// <summary>How many times a line's full Goods cost the Stockpile must hold.</summary>
    public int HeroLineStockFactor { get; set; }

    /// <summary>The share of its HP below which a building under fire is braced, or a damaged one repaired.</summary>
    public float HeroHurtBuildingShare { get; set; }

    /// <summary>The share of a site's work left that makes calling Workers to it worth it.</summary>
    public float HeroSiteWorkLeft { get; set; }

    /// <summary>How many busy buildings near the Hero make Cranking them all at once worth it.</summary>
    public int HeroBuildingsToCrank { get; set; }

    /// <summary>How many finished buildings make collecting taxes from them worth it.</summary>
    public int HeroBuildingsToTax { get; set; }

    /// <summary>How long Units sent through a portal may take before they get other Orders, in seconds.</summary>
    public float HeroTravelMaxSeconds { get; set; }

    /// <summary>How near the portal a Unit must be to be sent through it, in meters.</summary>
    public float HeroTravellerRadius { get; set; }

    /// <summary>How many Workers at once the Bot sends to carry off Piles.</summary>
    public int PileWorkers { get; set; }

    /// <summary>How far by the ground from its HQ a Pile may lie for the Bot to send Workers there, in meters.</summary>
    public float PileMaxDistance { get; set; }

    /// <summary>How far by the ground from its HQ a Deposit may lie for the Bot to build on it, in meters.</summary>
    public float DepositSiteMaxDistance { get; set; }

    /// <summary>How long in a match the Bot waits for a Worker to look at such a Deposit before it builds elsewhere, in seconds.</summary>
    public float DepositScoutSeconds { get; set; }

    /// <summary>How long into a match a Bot goes all in where a Raw resource it gathers comes in slowly, when its Faction's plan doesn't say, in seconds.</summary>
    public float SlowAllInAfterSeconds { get; set; }

    /// <summary>The share of its HP a building must have for the Bot to Crank it.</summary>
    public float CrankStartHpShare { get; set; }

    /// <summary>The share of its HP at which the Bot turns a Crank off, well before the building explodes.</summary>
    public float CrankStopHpShare { get; set; }

    /// <summary>How many armed fighters each one without a weapon, who strengthens them, goes with.</summary>
    public int FightersPerHelper { get; set; }

    /// <summary>The chance of keeping an offered Oath from which the Bot swears it.</summary>
    public float OathMinChance { get; set; }

    /// <summary>The chance the Bot gives an Oath it has all it takes for.</summary>
    public float OathChanceDone { get; set; }

    /// <summary>The chance it gives one that looks good.</summary>
    public float OathChanceLikely { get; set; }

    /// <summary>The chance it gives one it just has enough fighters for.</summary>
    public float OathChanceEven { get; set; }

    /// <summary>The chance it gives one that looks bad.</summary>
    public float OathChanceUnlikely { get; set; }

    /// <summary>How much a little more in its favour adds to a chance.</summary>
    public float OathChanceStep { get; set; }

    /// <summary>The chance that part of what an Oath takes comes near to as it nears the whole.</summary>
    public float OathChancePart { get; set; }

    /// <summary>How far an Oath may lag behind its time before the Bot would change it, as a share of both.</summary>
    public float OathChangeLag { get; set; }

    /// <summary>How many Workers keep gathering while the Bot has sworn to Retrain fighters.</summary>
    public int OathWorkersMin { get; set; }

    /// <summary>How many of one kind of building it has at most by those it adds for an Oath.</summary>
    public int OathBuildingsMax { get; set; }

    /// <summary>How far past the middle of the way to the enemy's HQ it holds ground for an Oath, as a share of that way.</summary>
    public float OathGroundShare { get; set; }

    /// <summary>The Hoard level it wants before it attacks, and keeps from then on while it has fighters enough and nobody is at its HQ.</summary>
    public int HoardAttackLevel { get; set; }

    /// <summary>How many seconds at most a wave that is ready waits for that level.</summary>
    public float HoardMaxWaitSeconds { get; set; }

    /// <summary>How many Workers keep gathering once its Hoard is above the highest level; the others become fighters.</summary>
    public int HoardWorkersMin { get; set; }

    /// <summary>How near a thief or the building it robs an enemy that fights may come before the Bot pulls the thief back, in meters.</summary>
    public float ThiefDangerRadius { get; set; }

    /// <summary>How long the Bot leaves a building alone after enemies were there or it held nothing, in seconds.</summary>
    public float ThiefWarySeconds { get; set; }

    /// <summary>How long a thief that is ready waits at a building with nothing to take, or for its turn, before it tries another, in seconds.</summary>
    public float ThiefPatienceSeconds { get; set; }

    /// <summary>How far round an enemy's starting HQ thieves look for its Stations, at the Deposits there, in meters.</summary>
    public float ThiefScoutRadius { get; set; }

    /// <summary>How many fighters at home the Bot sends after each enemy thief it sees.</summary>
    public int ThiefHunters { get; set; }

    /// <summary>How far from the nearest of its own buildings they follow it, in meters.</summary>
    public float ThiefHuntRadius { get; set; }

    /// <summary>How much of a neighbour bonus one more metre from its HQ outweighs, as a share of 1, when the Bot looks for a site beside other buildings.</summary>
    public float NeighbourWalkPenalty { get; set; }

    /// <summary>How many spots a metre apart Units must still be able to walk to around each building after the Bot placed one beside it.</summary>
    public int NeighbourOpenSpots { get; set; }

    /// <summary>How many of the best sites beside other buildings the Bot checks for closing anyone in before it places the building apart.</summary>
    public int NeighbourSitesTried { get; set; }

    /// <summary>How much more than twice the scarcest Good a Stockpile holds of another before a Worker changes Station, for a plan that staffs by need.</summary>
    public int NeedStaffingMargin { get; set; }

    /// <summary>How many Workers at most the Bot sends at a time to bring what the Bill on its HQ lacks.</summary>
    public int BillCarriers { get; set; }

    /// <summary>For how many who eat the Bot sends one Worker to gather wild food when it runs short.</summary>
    public int EatersPerGatherer { get; set; }

    /// <summary>How long before a Storm the Bot rings the bell, in seconds: enough to walk home, without losing more work than that.</summary>
    public float StormBellSeconds { get; set; }

    /// <summary>How long before a Storm the Bot builds a Shelter before all else, in seconds.</summary>
    public float StormShelterSeconds { get; set; }

    /// <summary>In a world where cold buildings freeze, how many Stations stand before the Bot builds the one for what its fires burn.</summary>
    public int StationsBeforeFuel { get; set; }

    /// <summary>How much fuel it wants to have for each fire before it builds one more, or lets them burn double in a Storm.</summary>
    public int FuelPerFire { get; set; }

    /// <summary>How many times what a whole deal takes of a Good the Bot has to hold of it to agree.</summary>
    public int OfferStockFactor { get; set; }

    /// <summary>How many Workers the Bot sends to a Map event where it promised to help.</summary>
    public int HelpWorkers { get; set; }

    /// <summary>How many times as many Workers as it sends a Bot has to have before it promises any.</summary>
    public int WorkersPerHelper { get; set; }

    /// <summary>The loads of a Good a Bot has to have before it promises some of it.</summary>
    public int HelpLoadsToSpare { get; set; }

    /// <summary>With meals for less than this many times the warning time (<see cref="PeopleRecord.LowFoodSeconds"/>) in store the Bot looks for more: it takes a while until more comes in.</summary>
    public int FoodWarnings { get; set; }

    /// <summary>With what is used on its Units in store for less than this share of them, the Bot has more made.</summary>
    public float CareLowShare { get; set; }

    /// <summary>What share of the room in its HQ the Bot fills with what a factory makes when it makes nothing for its Units.</summary>
    public float CareHqShare { get; set; }

    /// <summary>How long a Worker walks without getting anywhere before the Bot sends it back, in seconds.</summary>
    public float JamSeconds { get; set; }

    /// <summary>How many Construction sites the Bot has at most where Goods have to be brought to them.</summary>
    public int SitesAtOnce { get; set; }

    /// <summary>How much of its Good among the pieces of a fill in its reach makes a Station as good as it gets.</summary>
    public float FillStationGoods { get; set; }

    /// <summary>How many metres further from its HQ the Bot puts a Station for that, instead of one with next to nothing in reach.</summary>
    public float FillStationMeters { get; set; }

    /// <summary>How much a metre from the HQ to such a Station counts where its Goods have to be brought home; 1 elsewhere.</summary>
    public float FillStationHaulWeight { get; set; }

    /// <summary>How many Workers the Bot sends to cut a way through a fill at most.</summary>
    public int WayCutters { get; set; }

    /// <summary>How many Workers the Bot has take apart Deposits that came, such as wrecks, at most.</summary>
    public int WreckWorkers { get; set; }

    /// <summary>How many Goods a Worker has to bring home from one in a minute, with all its ways, for a Bot that fights to send it.</summary>
    public float WreckGoodsPerMinute { get; set; }

    /// <summary>How far from its HQ it sends Workers to one at most, in metres on foot.</summary>
    public float WreckMaxDistance { get; set; }

    /// <summary>How long one Worker may take for a way to a Deposit that is closed in for the Bot to cut it, in seconds. To an enemy it cuts any way.</summary>
    public float DepositWayMaxSeconds { get; set; }

    public BotTuningValues Clone()
    {
        return (BotTuningValues)MemberwiseClone();
    }
}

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
            OfferStockFactor = OfferStockFactor,
            HelpWorkers = HelpWorkers,
            WorkersPerHelper = WorkersPerHelper,
            HelpLoadsToSpare = HelpLoadsToSpare,
            FoodWarnings = FoodWarnings,
            CareLowShare = CareLowShare,
            CareHqShare = CareHqShare,
            JamSeconds = JamSeconds,
            SitesAtOnce = SitesAtOnce,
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
        OfferStockFactor = OfferStockFactor,
        HelpWorkers = HelpWorkers,
        WorkersPerHelper = WorkersPerHelper,
        HelpLoadsToSpare = HelpLoadsToSpare,
        FoodWarnings = FoodWarnings,
        CareLowShare = CareLowShare,
        CareHqShare = CareHqShare,
        JamSeconds = JamSeconds,
        SitesAtOnce = SitesAtOnce,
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
