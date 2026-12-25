using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// A test-only Faction that makes no fighters: its Villagers Retrain into Pikemen and Slingers at a
/// Drill yard, two at a time, and back.
/// </summary>
internal static class TestRetraining
{
    public static readonly DefinitionId Village = new("test_village");
    public static readonly DefinitionId Elder = new("test_elder_hall");

    /// <summary>Holds two Units at once: Villager to Pikeman or Slinger, either back to Villager.</summary>
    public static readonly DefinitionId Yard = new("test_drill_yard");

    /// <summary>The Worker: 80 HP, gathers, builds, melee.</summary>
    public static readonly DefinitionId Villager = new("test_villager");

    /// <summary>A fighter of 110 HP that strikes in melee and has no Magazine.</summary>
    public static readonly DefinitionId Pikeman = new("test_pikeman");

    /// <summary>A fighter of 60 HP with a Magazine of 24 Ammo.</summary>
    public static readonly DefinitionId Slinger = new("test_slinger");

    public const int Places = 2;
    public const int YardHp = 400;
    public const float PikemanSeconds = 4f;
    public const float SlingerSeconds = 6f;
    public const float VillagerSeconds = 2f;

    public static readonly GoodAmounts PikemanCost = [new GoodAmount(ShippedGoods.Wood, 11), new GoodAmount(ShippedGoods.Metal, 6)];
    public static readonly GoodAmounts SlingerCost = [new GoodAmount(ShippedGoods.Metal, 3), new GoodAmount(ShippedGoods.Crystal, 5)];

    /// <summary><paramref name="definitions"/> with this Faction added last.</summary>
    public static MatchDefinitions With(MatchDefinitions definitions)
    {
        UnitRecord worker = definitions.GetUnit(TestMatches.Worker);
        UnitRecord fighter = definitions.GetUnit(TestMatches.CombatRobot);
        return definitions.With(
            units:
            [
                .. definitions.Units,
                worker with { Id = Villager, MaxHp = 80 },
                fighter with { Id = Pikeman, MaxHp = 110, Weapon = new WeaponRecord { Damage = 12, Interval = 1f, Range = 1.25f, PicksTargets = true } },
                fighter with { Id = Slinger, MaxHp = 60 },
            ],
            buildings:
            [
                .. definitions.Buildings,
                definitions.GetBuilding(TestMatches.Hq) with { Id = Elder },
                new BuildingRecord
                {
                    Id = Yard,
                    Buildable = true,
                    MaxHp = YardHp,
                    SightRange = 8f,
                    ConstructionSeconds = 10f,
                    WidthCells = 4,
                    DepthCells = 4,
                    Cost = [new GoodAmount(ShippedGoods.Wood, 40)],
                    Places = Places,
                    Retrains =
                    [
                        new RetrainRecord { From = Villager, To = Pikeman, Cost = PikemanCost, Seconds = PikemanSeconds },
                        new RetrainRecord { From = Villager, To = Slinger, Cost = SlingerCost, Seconds = SlingerSeconds },
                        new RetrainRecord { From = Pikeman, To = Villager, Seconds = VillagerSeconds },
                        new RetrainRecord { From = Slinger, To = Villager, Seconds = VillagerSeconds },
                    ],
                },
            ],
            factions:
            [
                .. definitions.Factions,
                new FactionRecord
                {
                    Id = Village,
                    Hq = Elder,
                    Buildings = [Elder, TestMatches.Station, TestMatches.OreStation, TestMatches.MetalFactory, TestMatches.MunitionsFactory, Yard],
                    OpeningUnits = [new OpeningUnits(Villager, 4)],
                    OpeningGoods = [new GoodAmount(ShippedGoods.Wood, 100), new GoodAmount(ShippedGoods.Ore, 40)],
                    UnitCap = 12,
                    BotPlan = new BotPlanRecord
                    {
                        Opening = [TestMatches.Station, TestMatches.OreStation, TestMatches.MetalFactory, Yard],
                        Expansions = [new BotExpansionRecord { Building = Yard, MaxCount = 2 }],
                        StockedFighterCosts = 2,
                        UnderstaffedDonorPenalty = 200f,
                        CargoDonorPenalty = 50f,
                        CrewReleaseStock = 3,
                    },
                },
            ]);
    }

    /// <summary>The test definitions with this Faction and every change taking <paramref name="seconds"/>, for what happens during one.</summary>
    public static MatchDefinitions WithTrainingOf(float seconds)
    {
        MatchDefinitions definitions = With(TestMatches.Definitions());
        return definitions.With(buildings:
        [
            .. definitions.Buildings.Select(building => building with { Retrains = [.. building.Retrains.Select(change => change with { Seconds = seconds })] }),
        ]);
    }

    /// <summary>
    /// A 1v1 on 48 m of flat ground without openings: Cyan plays this Faction, with plenty of every
    /// Good and a finished Drill yard at the centre, Orange the Clankers.
    /// </summary>
    public static Match OnFlatGround(out EntityId yard, bool fogOfWar = false, MatchDefinitions? definitions = null)
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7)
        {
            FogOfWar = fogOfWar,
            MapSize = new Vector2(48f, 48f),
            Factions = [Village, TestFactions.Clankers],
        };
        Match match = new(settings, definitions ?? With(TestMatches.Definitions()), new DotRecastPathfinder(MapTerrain.CreateFlat(48, 48)));
        TestMatches.SetGoods(match, SideId.Cyan, [.. match.Definitions.Goods.Select(good => new GoodAmount(good.Id, 100))]);
        yard = match.AddBuilding(SideId.Cyan, Yard, Vector3.Zero);
        return match;
    }

    /// <summary>A 1v1 on a generated Map with the shipped definitions and Fog of war: Cyan plays this Faction and opens as it does, Orange the Clankers.</summary>
    public static Match OnGeneratedMap(int seed = 4242, float startingResourcesMultiplier = 1f, MatchDefinitions? definitions = null)
    {
        GeneratedMap map = MapGenerator.Generate(TestMapSettings.Default, seed, TestMapRules.Shipped()).Map
            ?? throw new System.InvalidOperationException($"Seed {seed} made no Map.");
        MatchStartSettings settings = new(MatchFormat.OneVsOne, seed)
        {
            Map = map,
            Factions = [Village, TestFactions.Clankers],
            SidesKnowingEnemyHqs = MatchFormats.Sides(MatchFormat.OneVsOne),
            StartingResourcesMultiplier = startingResourcesMultiplier,
        };
        return new Match(settings, definitions ?? With(ShippedDefinitions.Create()), new DotRecastPathfinder(map.Terrain));
    }

    /// <summary>Orders <paramref name="units"/> to Retrain at <paramref name="building"/>, given by the first Unit's Side, and runs the tick it applies in.</summary>
    public static OrderOutcome Retrain(Match match, EntityId building, DefinitionId to, params EntityId[] units) =>
        TestMatches.Order(match, match.GetUnit(units[0]).Side, MatchOrder.Retrain(match.GetUnit(units[0]).Side, units, building, to));

    /// <summary>The Unit of <paramref name="id"/> while it is inside a building; null otherwise.</summary>
    public static UnitState? Inside(Match match, EntityId id) => match.UnitsInside.FirstOrDefault(unit => unit.Id == id);

    /// <summary>Runs ticks until Unit <paramref name="id"/> is inside a building.</summary>
    public static void AwaitInside(Match match, EntityId id, float maxSeconds = 10f) =>
        Assert.True(TestMatches.RunUntil(match, () => Inside(match, id) != null, maxSeconds), $"Unit {id} did not go in.");

    /// <summary>Runs ticks until Unit <paramref name="id"/> stands outside as a <paramref name="job"/>.</summary>
    public static void AwaitJob(Match match, EntityId id, DefinitionId job, float maxSeconds = 20f) =>
        Assert.True(TestMatches.RunUntil(match, () => match.TryGetUnit(id, out UnitState unit) && unit.Definition == job, maxSeconds), $"Unit {id} did not become a {job}.");
}
