namespace NexusClash.Simulation.Definitions;

/// <summary>The Bot's tuning whatever its Faction: Reserve and wave sizes, timings, radii and Worker targets. What names a Faction's own content is its <see cref="BotPlanRecord"/>.</summary>
public sealed record BotTuningRecord
{
    public int ReserveCount { get; init; }
    public int AttackLaunchCount { get; init; }
    public int FallbackLaunchCount { get; init; }
    public float FallbackWaitSeconds { get; init; }
    public float DecisionInterval { get; init; }
    public float HqDefenseRadius { get; init; }
    public float LocalThreatRadius { get; init; }
    public float RouteTargetRadius { get; init; }
    public float ThreatClearGraceSeconds { get; init; }
    public float RallyDistanceFromHq { get; init; }
    public float RallyArrivalTolerance { get; init; }
    public float RegroupRadius { get; init; }
    public float PreferredBuildingSeparation { get; init; }
    public float PlacementThreatRadius { get; init; }
    public float MaxBuildDetourFactor { get; init; }
    public int MinDonorStationWorkers { get; init; }
    public int OpeningDesiredWorkersMin { get; init; }
    public int PostOpeningDesiredWorkersMin { get; init; }
    public int MaxDesiredWorkers { get; init; }
    public float WaveRetargetDistance { get; init; }
    public int SecondHqMinWorkers { get; init; }
    public float SecondHqMinDistance { get; init; }
    public int SecondHqRingCount { get; init; }
    public float SecondHqRingStep { get; init; }
    public float WaveStoppingDistance { get; init; }

    /// <summary>The share of its HP below which the Bot's Hero leaves the fight to heal.</summary>
    public float HeroRetreatHpShare { get; init; }

    /// <summary>How many times its revive cost the Stockpile must hold before the Bot pays for its Hero.</summary>
    public float HeroReviveStockFactor { get; init; }

    /// <summary>How near an enemy that fights must be for the Hero to count as in a fight.</summary>
    public float HeroEngageRadius { get; init; }

    /// <summary>How far from the middle of its attack group the Hero goes.</summary>
    public float HeroLeashRadius { get; init; }

    /// <summary>How many enemies close together are worth an ability that hits an area.</summary>
    public int HeroClusterSize { get; init; }

    /// <summary>The share of its HP a Hero that heals without a Hero building goes back to the fight with.</summary>
    public float HeroHealedHpShare { get; init; }

    /// <summary>How close to the point it goes to the Hero stops, in meters.</summary>
    public float HeroFollowStoppingDistance { get; init; }

    /// <summary>How lately something must have been hit to count as under fire, in seconds.</summary>
    public float HeroUnderFireSeconds { get; init; }

    /// <summary>How many Units around the Hero make speeding them up worth it.</summary>
    public int HeroUnitsToSpeedUp { get; init; }

    /// <summary>How many Units around the Hero make shielding them or calling them to help worth it.</summary>
    public int HeroUnitsToHelp { get; init; }

    /// <summary>How many enemies on one line make hitting them all worth it.</summary>
    public int HeroEnemiesOnALine { get; init; }

    /// <summary>How many times a line's full Goods cost the Stockpile must hold.</summary>
    public int HeroLineStockFactor { get; init; }

    /// <summary>The share of its HP below which a building under fire is braced, or a damaged one repaired.</summary>
    public float HeroHurtBuildingShare { get; init; }

    /// <summary>The share of a site's work left that makes calling Workers to it worth it.</summary>
    public float HeroSiteWorkLeft { get; init; }

    /// <summary>How many busy buildings near the Hero make Cranking them all at once worth it.</summary>
    public int HeroBuildingsToCrank { get; init; }

    /// <summary>How many finished buildings make collecting taxes from them worth it.</summary>
    public int HeroBuildingsToTax { get; init; }

    /// <summary>How long Units sent through a portal may take before they get other Orders, in seconds.</summary>
    public float HeroTravelMaxSeconds { get; init; }

    /// <summary>How near the portal a Unit must be to be sent through it, in meters.</summary>
    public float HeroTravellerRadius { get; init; }

    /// <summary>How many Workers at once the Bot sends to carry off Piles.</summary>
    public int PileWorkers { get; init; }

    /// <summary>How far by the ground from its HQ a Pile may lie for the Bot to send Workers there, in meters.</summary>
    public float PileMaxDistance { get; init; }

    /// <summary>How far by the ground from its HQ a Deposit may lie for the Bot to build on it, in meters.</summary>
    public float DepositSiteMaxDistance { get; init; }

    /// <summary>How long in a match the Bot waits for a Worker to look at such a Deposit before it builds elsewhere, in seconds.</summary>
    public float DepositScoutSeconds { get; init; }

    /// <summary>How long into a match a Bot goes all in where a Raw resource it gathers comes in slowly, when its Faction's plan doesn't say, in seconds.</summary>
    public float SlowAllInAfterSeconds { get; init; }

    /// <summary>The share of its HP a building must have for the Bot to Crank it.</summary>
    public float CrankStartHpShare { get; init; }

    /// <summary>The share of its HP at which the Bot turns a Crank off, well before the building explodes.</summary>
    public float CrankStopHpShare { get; init; }

    /// <summary>How many fighters with a weapon the Bot has for each one without, that only strengthens them.</summary>
    public int FightersPerHelper { get; init; }

    /// <summary>The Bot swears no Oath it is less likely to keep than this, from 0 to 1.</summary>
    public float OathMinChance { get; init; }

    /// <summary>The chance the Bot gives an Oath it has all it takes for.</summary>
    public float OathChanceDone { get; init; }

    /// <summary>The chance it gives one that looks good.</summary>
    public float OathChanceLikely { get; init; }

    /// <summary>The chance it gives one it just has enough fighters for.</summary>
    public float OathChanceEven { get; init; }

    /// <summary>The chance it gives one that looks bad.</summary>
    public float OathChanceUnlikely { get; init; }

    /// <summary>How much a little more in its favour adds to a chance.</summary>
    public float OathChanceStep { get; init; }

    /// <summary>The chance that part of what an Oath takes comes near to as it nears the whole.</summary>
    public float OathChancePart { get; init; }

    /// <summary>How far the share of an Oath that is done may be behind the share of its time that is gone before the Bot would change it, from 0 to 1.</summary>
    public float OathChangeLag { get; init; }

    /// <summary>How many Workers gather while the Bot has sworn to Retrain fighters.</summary>
    public int OathWorkersMin { get; init; }

    /// <summary>Of how many of a building at most the Bot adds another only for an Oath to finish some.</summary>
    public int OathBuildingsMax { get; init; }

    /// <summary>How far past the middle between the two HQs the Bot stands to hold ground, as a share of the way between them.</summary>
    public float OathGroundShare { get; init; }

    /// <summary>The Hoard level a Bot with that rule wants before it attacks, and keeps from then on.</summary>
    public int HoardAttackLevel { get; init; }

    /// <summary>How long a wave that is ready waits for that level at most, in seconds.</summary>
    public float HoardMaxWaitSeconds { get; init; }

    /// <summary>How many Workers gather once the Hoard is above its highest level, where more adds nothing.</summary>
    public int HoardWorkersMin { get; init; }

    /// <summary>How near a thief or the building it robs an enemy that fights may come before the Bot pulls the thief back, in meters.</summary>
    public float ThiefDangerRadius { get; init; }

    /// <summary>How long the Bot leaves a building alone after enemies were there or it held nothing, in seconds.</summary>
    public float ThiefWarySeconds { get; init; }

    /// <summary>How long a thief that is ready waits at a building with nothing to take, or for its turn, before it tries another, in seconds.</summary>
    public float ThiefPatienceSeconds { get; init; }

    /// <summary>How far round an enemy's starting HQ thieves look for its Stations, at the Deposits there, in meters.</summary>
    public float ThiefScoutRadius { get; init; }

    /// <summary>How many fighters at home the Bot sends after each enemy thief it sees.</summary>
    public int ThiefHunters { get; init; }

    /// <summary>How far from the nearest of its own buildings they follow it, in meters.</summary>
    public float ThiefHuntRadius { get; init; }

    /// <summary>How much of a neighbour bonus one more metre from its HQ outweighs, as a share of 1, when the Bot looks for a site beside other buildings.</summary>
    public float NeighbourWalkPenalty { get; init; }

    /// <summary>How many spots a metre apart Units must still be able to walk to around each building after the Bot placed one beside it.</summary>
    public int NeighbourOpenSpots { get; init; }

    /// <summary>How many of the best sites beside other buildings the Bot checks for closing anyone in before it places the building apart.</summary>
    public int NeighbourSitesTried { get; init; }

    /// <summary>How much more than twice the scarcest Good the Stockpile holds of another before a Worker changes Station, for a plan that staffs by need.</summary>
    public int NeedStaffingMargin { get; init; }

    /// <summary>How many Workers at most the Bot sends at a time to bring what the Bill on its HQ lacks.</summary>
    public int BillCarriers { get; init; }

    /// <summary>For how many who eat the Bot sends one Worker to gather wild food when it runs short.</summary>
    public int EatersPerGatherer { get; init; }

    /// <summary>How long before a Storm the Bot rings the bell, in seconds: enough to walk home, without losing more work than that.</summary>
    public float StormBellSeconds { get; init; }

    /// <summary>How long before a Storm the Bot builds a Shelter before all else, in seconds.</summary>
    public float StormShelterSeconds { get; init; }

    /// <summary>In a world where cold buildings freeze, how many Stations stand before the Bot builds the one for what its fires burn.</summary>
    public int StationsBeforeFuel { get; init; }

    /// <summary>How much fuel it wants to have for each fire before it builds one more, or lets them burn double in a Storm.</summary>
    public int FuelPerFire { get; init; }

    /// <summary>Where the ceiling comes down, how near one of its buildings a place has to be for the Bot to prop it up, in metres.</summary>
    public float PropWithinMeters { get; init; }

    /// <summary>How many times what a whole deal takes of a Good the Bot has to hold of it to agree.</summary>
    public int OfferStockFactor { get; init; }

    /// <summary>How many Workers the Bot sends to a Map event where it promised to help.</summary>
    public int HelpWorkers { get; init; }

    /// <summary>How many times as many Workers as it sends a Bot has to have before it promises any.</summary>
    public int WorkersPerHelper { get; init; }

    /// <summary>The loads of a Good a Bot has to have before it promises some of it.</summary>
    public int HelpLoadsToSpare { get; init; }

    /// <summary>With meals for less than this many times the warning time (<see cref="PeopleRecord.LowFoodSeconds"/>) in store the Bot looks for more: it takes a while until more comes in.</summary>
    public int FoodWarnings { get; init; }

    /// <summary>With what is used on its Units in store for less than this share of them, the Bot has more made.</summary>
    public float CareLowShare { get; init; }

    /// <summary>What share of the room in its HQ the Bot fills with what a factory makes when it makes nothing for its Units.</summary>
    public float CareHqShare { get; init; }

    /// <summary>How long a Worker walks without getting anywhere before the Bot sends it back, in seconds.</summary>
    public float JamSeconds { get; init; }

    /// <summary>How many Construction sites the Bot has at most where Goods have to be brought to them: at more of them builders wait for what nobody carries.</summary>
    public int SitesAtOnce { get; init; }

    /// <summary>How much the Bot keeps in store of a Good its plan doesn't name but its people or its factories use up.</summary>
    public int SupplyStock { get; init; }

    /// <summary>How much the Bot keeps in store of a Raw resource its plan names, where Goods lie in stores: with twice as much nobody gathers it until less than this is left.</summary>
    public int PlannedStock { get; init; }

    /// <summary>How long, in seconds, a Bot reckons with a force that made a wave turn back: until then it sends the next only when that is stronger.</summary>
    public float MetStrengthSeconds { get; init; }

    /// <summary>How much of its Good among the pieces of a fill in its reach makes a Station as good as it gets; what is near counts most.</summary>
    public float FillStationGoods { get; init; }

    /// <summary>How many metres further from its HQ the Bot puts a Station for that, instead of one with next to nothing in reach.</summary>
    public float FillStationMeters { get; init; }

    /// <summary>How much a metre from the HQ to such a Station counts in a mode where its Goods have to be brought home, against 1 elsewhere.</summary>
    public float FillStationHaulWeight { get; init; }

    /// <summary>How many Workers the Bot sends to cut a way through a fill at most.</summary>
    public int WayCutters { get; init; }

    /// <summary>How many Workers the Bot has take apart Deposits that came, such as wrecks, at most.</summary>
    public int WreckWorkers { get; init; }

    /// <summary>How many Goods a Worker has to bring home from one in a minute, with all its ways, for a Bot that fights to send it.</summary>
    public float WreckGoodsPerMinute { get; init; }

    /// <summary>How far from its HQ it sends Workers to one at most, in metres on foot.</summary>
    public float WreckMaxDistance { get; init; }

    /// <summary>How long one Worker may take for a way to a Deposit that is closed in for the Bot to cut it, in seconds. To an enemy it cuts any way.</summary>
    public float DepositWayMaxSeconds { get; init; }
}
