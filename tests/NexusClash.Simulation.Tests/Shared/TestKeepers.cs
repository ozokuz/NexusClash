using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// A test-only Faction whose buildings help those they touch, the Keepers: a Press gathers Honey around any
/// Deposit, their Hall (HQ) and Den take 4 Honey to halve a countdown, and in a School Keepers Retrain into Stingers,
/// who die of their own strike. Press and Den fit, as do Press and Post, Hall and School, and Kiln and Wood Station.
/// </summary>
internal static class TestKeepers
{
    public static readonly DefinitionId Keepers = new("test_keepers");
    public static readonly DefinitionId Honey = new("test_honey");
    public static readonly DefinitionId Hall = new("test_hall");
    public static readonly DefinitionId Den = new("test_den");
    public static readonly DefinitionId Press = new("test_press");
    public static readonly DefinitionId Kiln = new("test_kiln");
    public static readonly DefinitionId School = new("test_school");
    public static readonly DefinitionId Post = new("test_sting_post");
    public static readonly DefinitionId Keeper = new("test_keeper");
    public static readonly DefinitionId Stinger = new("test_stinger");

    public const float DenSeconds = 6f;
    public const int Price = 4;
    public const int StingDamage = 50;

    public static GoodAmounts Goods(int wood = 0, int ore = 0, int honey = 0) => [.. new[]
    {
        new GoodAmount(ShippedGoods.Wood, wood), new GoodAmount(ShippedGoods.Ore, ore), new GoodAmount(Honey, honey),
    }.Where(amount => amount.Amount > 0)];

    /// <summary><paramref name="definitions"/> with the Keepers as another Faction.</summary>
    public static MatchDefinitions AddTo(MatchDefinitions definitions)
    {
        BuildingRecord plain = definitions.GetBuilding(TestMatches.Station) with { StationGood = null, SightRange = 8f, Cost = Goods(wood: 10) };
        UnitRecord worker = definitions.GetUnit(TestMatches.Worker);
        ArrivalPriceRecord price = new(new GoodAmount(Honey, Price), 0.5f, LeastTimeLeft: 0.25f);
        return definitions.With(
            goods: [.. definitions.Goods, new GoodRecord { Id = Honey }],
            units:
            [
                .. definitions.Units,
                worker with
                {
                    Id = Keeper, BuildCost = [],
                    Gathering = worker.Gathering! with { Goods = [ShippedGoods.Wood, ShippedGoods.Ore, Honey] },
                },
                worker with
                {
                    Id = Stinger, BuildCost = [], Gathering = null, CanBuild = false,
                    Weapon = new WeaponRecord { Damage = StingDamage, Interval = 1f, Range = 1.25f, PicksTargets = true, KillsUser = true },
                },
            ],
            buildings:
            [
                .. definitions.Buildings,
                definitions.GetBuilding(TestMatches.Hq) with
                {
                    Id = Hall, Housing = 6, Arrivals = new ArrivalRecord(Keeper, 10_000f) { Price = price },
                },
                plain with { Id = Den, Housing = 3, Arrivals = new ArrivalRecord(Keeper, DenSeconds) { Price = price } },
                plain with { Id = Press, StationGood = Honey, GathersAroundDeposits = true },
                plain with { Id = Kiln, IsAutomaticFactory = true },
                plain with
                {
                    Id = School, WidthCells = 4, DepthCells = 2, Places = 2,
                    Retrains = [new RetrainRecord { From = Keeper, To = Stinger, Cost = Goods(honey: 2), Seconds = 2f }],
                },
                plain with { Id = Post, WidthCells = 2, DepthCells = 2, WeaponDamage = 5, ShotInterval = 1f, WeaponRange = 9f, WeaponGood = Honey },
            ],
            recipes:
            [
                .. definitions.Recipes,
                new FactoryRecipeRecord { Factory = Kiln, OutputGood = ShippedGoods.Ore, OutputAmount = 1, CycleSeconds = 10f, Inputs = Goods(wood: 1) },
            ],
            factions:
            [
                .. definitions.Factions,
                new FactionRecord
                {
                    Id = Keepers,
                    Hq = Hall,
                    Buildings = [Hall, TestMatches.Station, TestMatches.OreStation, Press, Den, Kiln, School, Post],
                    OpeningUnits = [new OpeningUnits(Keeper, 3)],
                    OpeningGoods = Goods(wood: 60, ore: 20, honey: 20),
                    UnitCap = 32,
                    Neighbours = new NeighboursRecord
                    {
                        Share = 0.08f,
                        FittingShare = 0.16f,
                        MostCounted = 6,
                        LeastDamageTaken = 0.04f,
                        Fitting = [new(Press, Den), new(Post, Press), new(Hall, School), new(Kiln, TestMatches.Station)],
                    },
                    BotPlan = new BotPlanRecord
                    {
                        Opening = [TestMatches.Station, Press],
                        SpareHousing = 1,
                        ArrivalPriceReserve = 10,
                        UnderstaffedDonorPenalty = 200f,
                        CargoDonorPenalty = 50f,
                    },
                },
            ]);
    }

    /// <summary>
    /// A match on 40 m of flat ground without openings: Cyan plays the Keepers and the rest the Clankers, unless
    /// <paramref name="factions"/> says otherwise; without Fog of war unless <paramref name="fogOfWar"/>.
    /// </summary>
    public static Match OnFlatGround(MatchFormat format = MatchFormat.OneVsOne, bool fogOfWar = false, IReadOnlyList<DefinitionId>? factions = null)
    {
        int others = MatchFormats.Sides(format).Count - 1;
        MatchStartSettings settings = new(format, 7)
        {
            FogOfWar = fogOfWar,
            MapSize = new Vector2(40f, 40f),
            Factions = [.. factions ?? [Keepers, .. Enumerable.Repeat(TestFactions.Clankers, others)]],
        };
        return new Match(settings, AddTo(TestMatches.Definitions()), TestMaps.FlatPathfinder(40, 40));
    }

    /// <summary>The Keepers, as Cyan, against the Clankers on a generated Map, each opening as its Faction does; Presses and Dens stand as soon as they are placed.</summary>
    public static Match OnGeneratedMap()
    {
        GeneratedMap map = TestMaps.Generate(TestMapSettings.Default, 4242, TestMapRules.Shipped()).Map!;
        MatchDefinitions definitions = AddTo(ShippedDefinitions.Create());
        definitions = definitions.With(buildings: [.. definitions.Buildings.Select(b => b.Id == Press || b.Id == Den ? b with { ConstructionSeconds = 0f } : b)]);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 4242) { Map = map, Factions = [Keepers, TestFactions.Clankers] };
        return new Match(settings, definitions, TestMaps.Pathfinder(map.Terrain));
    }

    /// <summary>A Cyan building with its lowest cell at (<paramref name="x"/>, <paramref name="z"/>) of the Build grid.</summary>
    public static EntityId Put(Match match, DefinitionId building, int x, int z, BuildRotation rotation = BuildRotation.Deg0, bool underConstruction = false, SideId side = SideId.Cyan) =>
        match.AddBuilding(side, building, new BuildPlacement(x, z, rotation), underConstruction);

    /// <summary>What <paramref name="viewer"/> (the building's owner by default) sees of <paramref name="building"/>'s bonus.</summary>
    public static NeighbourBonus? BonusOf(Match match, EntityId building, Viewer? viewer = null) =>
        Observer.Observe(match, viewer ?? Viewer.Of(match.GetBuilding(building).Side)).TryGetBuilding(building, out BuildingView view) ? view.Detail?.Neighbours : null;
}
