using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Victory;

using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Builds matches for tests from Match settings, definition records and a pathfinder, as the game does.</summary>
internal static class TestMatches
{
    public const int WoodYield = 300;
    public const int OreYield = 200;
    public const int CrystalYield = 100;

    public static readonly DefinitionId Hq = new("hq");
    public static readonly DefinitionId Station = new("wood_station");
    public static readonly DefinitionId Turret = new("turret");
    public static readonly DefinitionId OreStation = new("ore_station");

    /// <summary>A long building, 4 cells along x by 2 along z before any turn: for quarter turns.</summary>
    public static readonly DefinitionId Shed = new("test_shed");
    public static readonly DefinitionId Worker = new("worker");
    public static readonly DefinitionId CombatRobot = new("combat_robot");

    /// <summary>A Combat robot fast enough to outrun every other Unit and too tough to fall on the way: for leaving sight.</summary>
    public static readonly DefinitionId Runner = new("test_runner");
    public static readonly DefinitionId RobotFactory = new("robot_factory");
    public static readonly DefinitionId MetalFactory = new("metal_factory");
    public static readonly DefinitionId MunitionsFactory = new("munitions_factory");

    /// <summary>The Match mode the test definitions play: the last Team with an HQ wins, each Side has one Stockpile, and switching a recipe takes 8 s.</summary>
    public static readonly MatchModeRecord ShortCombat = new()
    {
        Id = new DefinitionId("short_combat"),
        Victory = VictoryRuleKind.HqDestruction,
        Logistics = LogisticsKind.SideStockpile,
        RecipeSwitchSeconds = 8f,
    };

    /// <summary>The Environment the test definitions play in. It lists no Raw resources: a test's Map comes with its own rules.</summary>
    public static readonly EnvironmentRecord Forest = new() { Id = new DefinitionId("forest_world"), RawResources = [], MaxElevationLevels = MapSettings.MaxElevationLevels };

    public const int UnitCap = 6;
    public const int MaxWaitingUnits = 4;

    /// <summary>
    /// Wood, Ore and Crystal with their Deposit yields; an HQ, a Wood Station (50 Wood, 10 s) and a
    /// Turret (at most one per Side, 12 damage every 1.2 s within 9 m), an Ore Station, a 4 by 2 cell Shed; a Robot Factory, a
    /// Metal Factory (2 Ore → 1 Metal, 4 s) and a Munitions Factory (1 Metal + 1 Crystal → 5 Ammo, 5 s); the
    /// Worker (30 Wood, 2 s) and the Combat robot (40 Ore + 10 Metal, 3 s); a Unit cap of 6 and 4 Units waiting per Robot Factory; the shipped
    /// construction, placement, recovery, movement and avoidance rules; the test Runner; and the test Striker and Wrecker (<see cref="TestDamage"/>).
    /// </summary>
    public static MatchDefinitions Definitions() => TestDamage.WithAttackers(new(
        new MatchRulesRecord
        {
            MaxWaitingUnits = MaxWaitingUnits,
            ConstructionMaxSpeedMultiplier = 2f,
            ConstructionAdditionalBuilderDecay = 0.5f,
            PlacementBoundsMargin = 0.5f,
            PlacementUnitClearancePadding = 0.2f,
            PlacementDepositClearancePadding = 0.3f,
            PlacementObstacleClearancePadding = 0.2f,
            ClearingMetersPerWorker = 6f,
            ClearingMetersPerSecond = 3f,
            ClearingLookAgainSeconds = 1f,
            RecoveryDelaySeconds = 5f,
            BuildingRegenFractionPerSecond = 0.02f,
            DeconstructRefundFraction = 0.5f,
            DeconstructDurationFraction = 0.5f,
            RemovalUnderAttackSeconds = 5f,
            MovingAvoidancePriority = 40,
            IdleAvoidancePriority = 60,
            GroupDestinationSpacing = 1.6f,
            AvoidanceNeighbourDistance = 4f,
            AvoidanceTimeHorizon = 1.0f,
            AvoidanceWallTimeHorizon = 0.2f,
            AvoidanceFootprintWallSlack = 0f,
            AvoidancePairClearanceShare = 1f,
            AvoidanceGoFirstOverlap = 0.05f,
            AvoidanceMaxNeighbours = 10,
            StepAsideHeldUpShare = 0.5f,
            StepAsideContactMargin = 0.6f,
            StepAsideTouchingMargin = 0.05f,
            StepAsideClearance = 0.15f,
            StepAsideLookout = 8f,
            StepAsideStoppingDistance = 0.2f,
            StepAsideOpenReach = 0.75f,
            StepAsideDetour = 1.5f,
            StepAsideAngleSteps = 16,
            StepAsideRings = [0.75f, 1.25f, 1.75f, 2.5f, 3.5f, 5f],
            WaypointReachDistance = 0.5f,
            FallbackUnitRadius = 0.25f,
            ResourceStationDepositRange = 12f,
            UnitHqHealPerSecond = 5f,
            UnitHqHealRange = 8f,
            ConstructionSiteSightRange = 3f,
            OpeningWorkerSpacing = 2.5f,
            OpeningWorkerSampleDistance = 6f,
            CombatRepathSeconds = 0.35f,
            CombatStoppingDistance = 0.2f,
            MoveStoppingDistance = 0.5f,
            WeaponRangeTolerance = 0.05f,
            MeleeRangeTolerance = 0.15f,
            ChargeScanPaths = 3,
            RearmReachTolerance = 0.15f,
            WorkerStopDistance = 0.25f,
            MeleeStopDistance = 0.2f,
            WorkerRepathSeconds = 0.35f,
            PathEndpointTolerance = 1.15f,
            MinimumProductionSeconds = 0.05f,
            SpawnRingMargins = [0.9f, 1.7f, 2.6f, 3.8f],
            SpawnRingSteps = 16,
            MinimumGroupSpacing = 1.2f,
            OrderPointSeparation = 0.85f,
            OrderPointRings = 5,
            OrderPointAngleSteps = 12,
            EvacuateBelowHpShare = 0.25f,
            ReopenAboveHpShare = 0.5f,
        },
        new BotTuningRecord(),
        goods:
        [
            new GoodRecord { Id = new DefinitionId("wood"), DepositYield = WoodYield },
            new GoodRecord { Id = new DefinitionId("ore"), DepositYield = OreYield },
            new GoodRecord { Id = new DefinitionId("crystal"), DepositYield = CrystalYield },
            new GoodRecord { Id = new DefinitionId("metal") },
            new GoodRecord { Id = new DefinitionId("ammo") },
        ],
        units:
        [
            new UnitRecord { Id = Worker, CanBuild = true, BuildCost = [new GoodAmount(new DefinitionId("wood"), 30)], BuildSeconds = 2f, MaxHp = 80, Speed = 3.5f, SightRange = 10f,
                Gathering = new GatheringRecord { Goods = [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal], CarryCapacity = 10, FillSeconds = 8f, UnloadSeconds = 1f },
                Weapon = new WeaponRecord { Damage = 5, Interval = 1f, Range = 1.25f }, InteractionReach = 1.25f, Radius = 0.25f },
            new UnitRecord { Id = CombatRobot, BuildSeconds = 3f,
                BuildCost = [new GoodAmount(new DefinitionId("ore"), 40), new GoodAmount(new DefinitionId("metal"), 10)], MaxHp = 120, Speed = 3f, SightRange = 12f,
                Weapon = new WeaponRecord { Damage = 10, Interval = 1f, Range = 7f, PicksTargets = true, Magazine = new MagazineRecord(24, ShippedGoods.Ammo) }, InteractionReach = 1.25f, Radius = 0.25f },
            new UnitRecord { Id = Runner, MaxHp = 1_000_000, Speed = 12f, SightRange = 12f,
                Weapon = new WeaponRecord { Damage = 10, Interval = 1f, Range = 7f, PicksTargets = true, Magazine = new MagazineRecord(24, ShippedGoods.Ammo) }, InteractionReach = 1.25f, Radius = 0.25f },
        ],
        buildings:
        [
            new BuildingRecord { Id = Hq, IsHq = true, MaxPerSide = 2, Buildable = true, MaxHp = 1000, SightRange = 14f, ConstructionSeconds = 60f, WidthCells = 4, DepthCells = 4,
                Cost = [new GoodAmount(new DefinitionId("wood"), 150), new GoodAmount(new DefinitionId("ore"), 100)] },
            new BuildingRecord { Id = Station, Buildable = true, MaxHp = 200, SightRange = 8f, ConstructionSeconds = 10f, WidthCells = 3, DepthCells = 3,
                StationGood = new DefinitionId("wood"), Cost = [new GoodAmount(new DefinitionId("wood"), 50)] },
            new BuildingRecord { Id = OreStation, Buildable = true, MaxHp = 200, ConstructionSeconds = 10f, WidthCells = 3, DepthCells = 3,
                StationGood = new DefinitionId("ore"), Cost = [new GoodAmount(new DefinitionId("wood"), 50)] },
            new BuildingRecord { Id = Turret, Buildable = true, MaxPerSide = 1, MaxHp = 300, ConstructionSeconds = 8f, WidthCells = 2, DepthCells = 2,
                Cost = [new GoodAmount(new DefinitionId("wood"), 30), new GoodAmount(new DefinitionId("ore"), 20)],
                WeaponDamage = 12, ShotInterval = 1.2f, WeaponRange = 9f, WeaponGood = ShippedGoods.Ammo },
            new BuildingRecord { Id = Shed, Buildable = true, MaxHp = 200, ConstructionSeconds = 10f, WidthCells = 4, DepthCells = 2,
                Cost = [new GoodAmount(new DefinitionId("wood"), 20)] },
            new BuildingRecord { Id = RobotFactory, Produces = [Worker, CombatRobot, Runner], Buildable = true, MaxHp = 600, ConstructionSeconds = 20f,
                WidthCells = 4, DepthCells = 4, Cost = [new GoodAmount(new DefinitionId("wood"), 100)] },
            new BuildingRecord { Id = MetalFactory, IsAutomaticFactory = true, Buildable = true, MaxHp = 400, ConstructionSeconds = 15f,
                WidthCells = 3, DepthCells = 3, Cost = [new GoodAmount(new DefinitionId("wood"), 80)] },
            new BuildingRecord { Id = MunitionsFactory, IsAutomaticFactory = true, RearmGood = ShippedGoods.Ammo, Buildable = true, MaxHp = 400, ConstructionSeconds = 15f,
                WidthCells = 3, DepthCells = 3, Cost = [new GoodAmount(new DefinitionId("wood"), 80)] },
        ],
        recipes:
        [
            new FactoryRecipeRecord { Id = MetalFactory, Factory = MetalFactory, Outputs = [new GoodAmount(new DefinitionId("metal"), 1)], CycleSeconds = 4f,
                Inputs = [new GoodAmount(new DefinitionId("ore"), 2)] },
            new FactoryRecipeRecord { Id = MunitionsFactory, Factory = MunitionsFactory, Outputs = [new GoodAmount(new DefinitionId("ammo"), 5)], CycleSeconds = 5f,
                Inputs = [new GoodAmount(new DefinitionId("metal"), 1), new GoodAmount(new DefinitionId("crystal"), 1)] },
        ],
        factions:
        [
            new FactionRecord
            {
                Id = TestFactions.Clankers,
                Hq = Hq,
                Buildings = [Hq, Station, OreStation, Turret, Shed, RobotFactory, MetalFactory, MunitionsFactory],
                OpeningGoods = [new GoodAmount(new DefinitionId("wood"), 200), new GoodAmount(new DefinitionId("ore"), 100)],
                UnitCap = UnitCap,
            },
        ],
        modes: [ShortCombat],
        environments: [Forest]));

    /// <summary>A 1v1 match on the Standard Map generated from <paramref name="seed"/>; without Fog of war unless <paramref name="fogOfWar"/>.</summary>
    public static Match OnGeneratedMap(int seed = 4242, float depositYieldMultiplier = 1f, bool fogOfWar = false)
    {
        MapGenerationResult result = TestMaps.Generate(TestMapSettings.Default, seed, OpenCountry.MapRules);
        GeneratedMap map = result.Map!;
        MatchStartSettings settings = new(MatchFormat.OneVsOne, seed) { Map = map, DepositYieldMultiplier = depositYieldMultiplier, FogOfWar = fogOfWar };
        return new Match(settings, Definitions(), TestMaps.Pathfinder(map.Terrain));
    }

    /// <summary>
    /// A match (1v1 unless <paramref name="format"/> says otherwise) with no generated Map, on 32 m of
    /// flat ground, holding no Deposits until a test adds some; without Fog of war unless <paramref name="fogOfWar"/>.
    /// </summary>
    public static Match OnFlatGround(int seed = 7, bool fogOfWar = false, MatchFormat format = MatchFormat.OneVsOne, IReadOnlyList<SideId>? sidesKnowingEnemyHqs = null,
        MatchDefinitions? definitions = null, int eventSeed = 0)
    {
        MatchStartSettings settings = new(format, seed)
        {
            EventSeed = eventSeed,
            FogOfWar = fogOfWar,
            MapSize = new System.Numerics.Vector2(32f, 32f),
            SidesKnowingEnemyHqs = sidesKnowingEnemyHqs ?? [],
        };
        return new Match(settings, definitions ?? Definitions(), TestMaps.FlatPathfinder(32, 32));
    }

    /// <summary>Submits <paramref name="side"/>'s order to place <paramref name="building"/> on the Build grid cells nearest <paramref name="at"/>.</summary>
    public static OrderOutcome Place(Match match, SideId side, DefinitionId building, System.Numerics.Vector3 at, uint tag = 0) =>
        Place(match, side, building, match.BuildGrid.Near(match.Definitions.GetBuilding(building), at), tag);

    /// <summary>Submits <paramref name="side"/>'s order to place <paramref name="building"/> at <paramref name="placement"/> on the Build grid.</summary>
    public static OrderOutcome Place(Match match, SideId side, DefinitionId building, BuildPlacement placement, uint tag = 0) =>
        Order(match, side, MatchOrder.PlaceBuilding(side, building, placement), new OrderTag(tag));

    /// <summary>Queues <paramref name="order"/> from <paramref name="issuer"/>, runs the tick it applies in, and returns its outcome.</summary>
    public static OrderOutcome Order(Match match, SideId issuer, MatchOrder order, OrderTag tag = default)
    {
        match.Submit(issuer, order, tag);
        TickResult result = ScenarioKeyframes.Step(match);
        return result.Outcomes[0];
    }

    /// <summary>Sets <paramref name="side"/>'s side-wide Goods to <paramref name="amounts"/> through the match's Goods.</summary>
    public static void SetGoods(Match match, SideId side, GoodAmounts amounts)
    {
        Assert.True(match.Goods.TryCharge(side, GoodsContext.SideWide, GoodsOf(match, side)));
        match.Goods.Deposit(side, GoodsContext.SideWide, amounts);
    }

    /// <summary>The finished, standing HQs <paramref name="side"/> has.</summary>
    public static int FinishedHqsOf(Match match, SideId side) => match.Buildings.Count(building =>
        building.Side == side && building.IsAlive && !building.IsUnderConstruction && match.Definitions.GetBuilding(building.Definition).IsHq);

    /// <summary>The Goods <paramref name="side"/> holds, side-wide.</summary>
    public static GoodAmounts GoodsOf(Match match, SideId side) => match.Goods.Available(side, GoodsContext.SideWide);

    /// <summary>Runs <paramref name="ticks"/> whole ticks through the one tick path, checking keyframes on the way.</summary>
    public static void RunTicks(Match match, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            ScenarioKeyframes.Step(match);
        }
    }

    /// <summary>Runs whole ticks until <paramref name="done"/> holds or <paramref name="maxSeconds"/> pass, and adds what happens to <paramref name="events"/>; true when it held.</summary>
    public static bool RunUntil(Match match, System.Func<bool> done, float maxSeconds, List<TickEvent>? events = null)
    {
        int ticks = (int)(maxSeconds * TickRate.TicksPerSecond);
        for (int i = 0; i < ticks; i++)
        {
            if (done())
            {
                return true;
            }

            IReadOnlyList<TickEvent> happened = ScenarioKeyframes.Step(match).Events;
            events?.AddRange(happened);
        }

        return done();
    }
}
