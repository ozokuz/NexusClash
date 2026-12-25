using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// A test-only second Faction for Bots, the Potters, that shares nothing with the Clankers but the
/// match: they gather Clay and Reeds, have a Unit for each of gathering Clay, gathering Reeds, building
/// and fighting, and may not place a second HQ.
/// </summary>
internal static class TestPotters
{
    public static readonly DefinitionId Potters = new("test_potters");
    public static readonly DefinitionId Clay = new("test_clay");
    public static readonly DefinitionId Reeds = new("test_reeds");
    public static readonly DefinitionId Brick = new("test_brick");
    public static readonly DefinitionId Arrows = new("test_arrows");

    public static readonly DefinitionId Hearth = new("test_hearth");
    public static readonly DefinitionId ClayPit = new("test_clay_pit");
    public static readonly DefinitionId ReedBed = new("test_reed_bed");

    /// <summary>Makes Brick from Clay and Reeds.</summary>
    public static readonly DefinitionId Kiln = new("test_kiln");

    /// <summary>Their Production building.</summary>
    public static readonly DefinitionId Camp = new("test_camp");

    /// <summary>Makes Arrows from Reeds, and Bowmen Rearm at it.</summary>
    public static readonly DefinitionId Fletchery = new("test_fletchery");

    public static readonly DefinitionId Digger = new("test_digger");
    public static readonly DefinitionId Cutter = new("test_cutter");
    public static readonly DefinitionId Mason = new("test_mason");
    public static readonly DefinitionId Bowman = new("test_bowman");

    /// <summary>The shipped definitions with the Potters as the second Faction.</summary>
    public static MatchDefinitions Definitions()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        UnitRecord worker = shipped.GetUnit(TestMatches.Worker);
        UnitRecord fighter = shipped.GetUnit(TestMatches.CombatRobot);
        BuildingRecord station = shipped.GetBuilding(TestMatches.Station);
        BuildingRecord factory = shipped.GetBuilding(TestMatches.MetalFactory) with { IsAutomaticFactory = false, Cost = Amounts(clay: 40, reeds: 25) };
        return shipped.With(
            goods:
            [
                .. shipped.Goods,
                new GoodRecord { Id = Clay, DepositYield = 200 },
                new GoodRecord { Id = Reeds, DepositYield = 200 },
                new GoodRecord { Id = Brick },
                new GoodRecord { Id = Arrows },
            ],
            units:
            [
                .. shipped.Units,
                worker with { Id = Digger, BuildCost = Amounts(brick: 4), CanBuild = false, Weapon = null, Gathering = worker.Gathering! with { Goods = [Clay] } },
                worker with { Id = Cutter, BuildCost = Amounts(brick: 4), CanBuild = false, Weapon = null, Gathering = worker.Gathering! with { Goods = [Reeds] } },
                worker with { Id = Mason, BuildCost = Amounts(brick: 4), Weapon = null, Gathering = null },
                fighter with { Id = Bowman, BuildCost = Amounts(brick: 8, reeds: 4), Weapon = fighter.Weapon! with { Magazine = new MagazineRecord(16, Arrows) } },
            ],
            buildings:
            [
                .. shipped.Buildings,
                shipped.GetBuilding(TestMatches.Hq) with { Id = Hearth, Cost = Amounts(clay: 120, reeds: 80) },
                station with { Id = ClayPit, Cost = Amounts(clay: 20, reeds: 10), StationGood = Clay },
                station with { Id = ReedBed, Cost = Amounts(clay: 20, reeds: 10), StationGood = Reeds },
                factory with { Id = Kiln, IsAutomaticFactory = true },
                factory with { Id = Camp, Produces = [Bowman, Mason, Digger, Cutter] },
                factory with { Id = Fletchery, IsAutomaticFactory = true, RearmGood = Arrows },
            ],
            recipes:
            [
                .. shipped.Recipes,
                new FactoryRecipeRecord { Id = Kiln, Factory = Kiln, Outputs = [new GoodAmount(Brick, 2)], CycleSeconds = 6f, Inputs = Amounts(clay: 2, reeds: 1) },
                new FactoryRecipeRecord { Id = Fletchery, Factory = Fletchery, Outputs = [new GoodAmount(Arrows, 12)], CycleSeconds = 6f, Inputs = Amounts(reeds: 1) },
            ],
            factions:
            [
                .. shipped.Factions,
                new FactionRecord
                {
                    Id = Potters,
                    Hq = Hearth,
                    Buildings = [ClayPit, ReedBed, Kiln, Camp, Fletchery],
                    OpeningUnits = [new OpeningUnits(Mason, 1), new OpeningUnits(Digger, 2), new OpeningUnits(Cutter, 1)],
                    OpeningGoods = Amounts(clay: 40, reeds: 20),
                    UnitCap = 20,
                    BotPlan = new BotPlanRecord
                    {
                        // The Turret is not theirs: the Bot passes over it.
                        Opening = [ClayPit, TestMatches.Turret, ReedBed, Kiln, Camp, Fletchery],
                        Expansions =
                        [
                            new BotExpansionRecord { Building = Kiln, MaxCount = 2, MinStockpile = Amounts(clay: 60, reeds: 40) },
                            new BotExpansionRecord { Building = Camp, MaxCount = 2 },
                        ],
                        StockedFighterCosts = 2,
                        UnderstaffedDonorPenalty = 200f,
                        CargoDonorPenalty = 50f,
                    },
                },
            ]);
    }

    /// <summary>
    /// A 1v1 with Fog of war on a generated Map that holds the Raw resources of both Factions, each
    /// Side knowing the enemy's starting HQ and opening as its Faction does; on <see cref="Definitions"/>
    /// unless <paramref name="definitions"/> says otherwise.
    /// </summary>
    public static Match OnGeneratedMap(int seed, DefinitionId cyan, DefinitionId orange, float startingResourcesMultiplier = 1f, MatchDefinitions? definitions = null)
    {
        MapGenerationRules shipped = TestMapRules.Shipped();
        MapGenerationRules rules = shipped with
        {
            RawResources =
            [
                .. shipped.RawResources,
                new RawResourceRules { Good = Clay, Deposits = new DepositCountRange(3, 6), ClusterRadius = 6.6f, FormsStarterClusters = true },
                new RawResourceRules { Good = Reeds, Deposits = new DepositCountRange(2, 3), ClusterRadius = 5f, FormsStarterClusters = true },
            ],
        };
        MapSettings settings = TestMapSettings.Standard(MapShape.Square, 128, 128) with
        {
            Clusters = [.. TestMapSettings.Clusters(wood: 10, ore: 10, crystal: 6), new ClusterCount(Clay, 10), new ClusterCount(Reeds, 10)],
        };
        GeneratedMap map = TestMaps.Generate(settings, seed, rules).Map ?? throw new System.InvalidOperationException($"Seed {seed} made no Map.");
        MatchStartSettings start = new(MatchFormat.OneVsOne, seed)
        {
            Map = map,
            Factions = [cyan, orange],
            SidesKnowingEnemyHqs = MatchFormats.Sides(MatchFormat.OneVsOne),
            StartingResourcesMultiplier = startingResourcesMultiplier,
        };
        return new Match(start, definitions ?? Definitions(), TestMaps.Pathfinder(map.Terrain));
    }

    private static Simulation.Goods.GoodAmounts Amounts(int clay = 0, int reeds = 0, int brick = 0) =>
        [new GoodAmount(Clay, clay), new GoodAmount(Reeds, reeds), new GoodAmount(Brick, brick)];
}
