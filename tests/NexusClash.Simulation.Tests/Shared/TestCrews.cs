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
/// The Faction of <see cref="TestRetraining"/> with buildings its people crew: a Bloomery and a Shrine
/// that stop without Villagers, and a Watchtower that fires without a Slinger and faster with one.
/// </summary>
internal static class TestCrews
{
    /// <summary>Makes 3 Metal from 2 Ore every 6 s at full speed.</summary>
    public static readonly DefinitionId Bloomery = new("test_bloomery");

    /// <summary>Makes 5 Ammo from 1 Crystal every 6 s at full speed, and Slingers Rearm at it.</summary>
    public static readonly DefinitionId Shrine = new("test_shrine");

    /// <summary>Fires every 2 s by itself.</summary>
    public static readonly DefinitionId Watchtower = new("test_watchtower");

    public const int Places = 3;
    public const float CycleSeconds = 6f;
    public const float ShotInterval = 2f;

    /// <summary>The ground beside a building at the centre, inside a Villager's reach of it.</summary>
    public static readonly Vector3 Beside = new(3f, 0f, 0f);

    public static MatchDefinitions Definitions() => With(TestRetraining.With(TestMatches.Definitions()));

    /// <summary><paramref name="definitions"/>, which have the Faction of <see cref="TestRetraining"/>, with its crewed buildings added.</summary>
    public static MatchDefinitions With(MatchDefinitions definitions)
    {
        CrewRecord villagers = new() { Members = [new CrewMemberRecord(TestRetraining.Villager, 0.5f)] };
        BuildingRecord building = new()
        {
            Id = Bloomery,
            Buildable = true,
            MaxHp = 400,
            SightRange = 8f,
            ConstructionSeconds = 10f,
            WidthCells = 4,
            DepthCells = 4,
            Cost = [new GoodAmount(ShippedGoods.Wood, 40)],
        };
        return definitions.With(
            buildings:
            [
                .. definitions.Buildings,
                building with { IsAutomaticFactory = true, Places = Places, Crew = villagers },
                building with { Id = Shrine, IsAutomaticFactory = true, RearmGood = ShippedGoods.Ammo, Places = Places, Crew = villagers },
                building with
                {
                    Id = Watchtower, WidthCells = 2, DepthCells = 2, SightRange = 12f,
                    WeaponDamage = 10, ShotInterval = ShotInterval, WeaponRange = 9f, WeaponGood = ShippedGoods.Ammo,
                    Places = 1, Crew = new CrewRecord { EmptySpeed = 1f, Members = [new CrewMemberRecord(TestRetraining.Slinger, 1f)] },
                },
            ],
            recipes:
            [
                .. definitions.Recipes,
                new FactoryRecipeRecord
                {
                    Id = Bloomery, Factory = Bloomery, Outputs = [new GoodAmount(ShippedGoods.Metal, 3)], CycleSeconds = CycleSeconds, Inputs = [new GoodAmount(ShippedGoods.Ore, 2)],
                },
                new FactoryRecipeRecord
                {
                    Id = Shrine, Factory = Shrine, Outputs = [new GoodAmount(ShippedGoods.Ammo, 5)], CycleSeconds = CycleSeconds, Inputs = [new GoodAmount(ShippedGoods.Crystal, 1)],
                },
            ],
            factions:
            [
                .. definitions.Factions.Select(faction => faction.Id == TestRetraining.Village
                    ? faction with { Buildings = [.. faction.Buildings, Bloomery, Shrine, Watchtower] }
                    : faction),
            ]);
    }

    /// <summary>
    /// A 1v1 on 48 m of flat ground without openings: Cyan plays the Faction, with 100 of every Good and
    /// a finished <paramref name="building"/> at the centre, Orange the Clankers.
    /// </summary>
    public static Match OnFlatGround(DefinitionId building, out EntityId id, bool fogOfWar = false, MatchDefinitions? definitions = null)
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7)
        {
            FogOfWar = fogOfWar,
            MapSize = new Vector2(48f, 48f),
            Factions = [TestRetraining.Village, TestFactions.Clankers],
        };
        Match match = new(settings, definitions ?? Definitions(), TestMaps.FlatPathfinder(48, 48));
        TestMatches.SetGoods(match, SideId.Cyan, [.. match.Definitions.Goods.Select(good => new GoodAmount(good.Id, 100))]);
        id = match.AddBuilding(SideId.Cyan, building, Vector3.Zero);
        return match;
    }

    /// <summary>Spawns <paramref name="count"/> Cyan Units of <paramref name="job"/> in a row, the first nearest to the centre.</summary>
    public static EntityId[] Spawn(Match match, DefinitionId job, int count, float firstX = 3f) =>
        [.. Enumerable.Range(0, count).Select(i => match.SpawnUnit(SideId.Cyan, job, new Vector3(firstX + i, 0f, 0f)))];

    /// <summary>Orders <paramref name="units"/> to crew <paramref name="building"/> and runs the tick it applies in.</summary>
    public static OrderOutcome Crew(Match match, EntityId building, params EntityId[] units) => TestOrders.For(match, MatchOrderKind.Crew, units, building);

    /// <summary>Lets <paramref name="units"/> out of <paramref name="building"/>, everyone when none are named, and runs the tick it applies in.</summary>
    public static OrderOutcome Release(Match match, EntityId building, params EntityId[] units) =>
        TestMatches.Order(match, SideId.Cyan, MatchOrder.ReleaseCrew(SideId.Cyan, building, units));

    /// <summary>Spawns <paramref name="count"/> Units of <paramref name="job"/> beside <paramref name="building"/>, sends them in and runs until they are.</summary>
    public static EntityId[] CrewWith(Match match, EntityId building, DefinitionId job, int count)
    {
        EntityId[] units = Spawn(match, job, count);
        Crew(match, building, units);
        foreach (EntityId unit in units)
        {
            TestRetraining.AwaitInside(match, unit);
        }

        return units;
    }

    /// <summary>True when Unit <paramref name="id"/> stands outside with nothing to do.</summary>
    public static bool IsIdleOutside(Match match, EntityId id) => match.TryGetUnit(id, out UnitState _) && match.IsUnitIdle(id);
}
