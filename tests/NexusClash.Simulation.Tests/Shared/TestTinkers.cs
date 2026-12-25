using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// A test-only Faction that lives off wrecks, the Tinkers: everything destroyed within 10 m of them leaves
/// Scrap, which their Tinkers carry to the Tinker HQ or a Scrapyard. All they build but the HQ can be Cranked.
/// A Tinker takes a whole place of the Unit cap and a Shiv half of one.
/// </summary>
internal static class TestTinkers
{
    public static readonly DefinitionId Tinkers = new("test_tinkers");
    public static readonly DefinitionId Scrap = new("test_scrap");
    public static readonly DefinitionId Hq = new("test_tinker_hq");
    public static readonly DefinitionId Scrapyard = new("test_scrapyard");
    public static readonly DefinitionId Shack = new("test_shack");
    public static readonly DefinitionId Post = new("test_post");
    public static readonly DefinitionId Pit = new("test_pit");
    public static readonly DefinitionId Tinker = new("test_tinker");
    public static readonly DefinitionId Shiv = new("test_shiv");
    public static readonly DefinitionId Bruiser = new("test_bruiser");

    public const float ScrapRange = 10f;
    public const float ScrapSeconds = 120f;
    public const int HqHousing = 4;
    public const int ShackHousing = 2;
    public const float ShackSeconds = 6f;
    public const float PitSeconds = 2f;

    public static readonly CrankRecord Crank = new() { WorkFactor = 2f, HpShareLostPerSecond = 0.03f, BlastDamage = 40, BlastRadius = 3f };

    public static GoodAmounts Goods(int wood = 0, int ore = 0, int scrap = 0) => [.. new[]
    {
        new GoodAmount(ShippedGoods.Wood, wood), new GoodAmount(ShippedGoods.Ore, ore), new GoodAmount(Scrap, scrap),
    }.Where(amount => amount.Amount > 0)];

    /// <summary><paramref name="definitions"/> with the Tinkers as another Faction.</summary>
    public static MatchDefinitions AddTo(MatchDefinitions definitions)
    {
        BuildingRecord station = definitions.GetBuilding(TestMatches.Station);
        BuildingRecord plain = station with { StationGood = null, SightRange = 8f, Crank = Crank };
        UnitRecord worker = definitions.GetUnit(TestMatches.Worker);
        UnitRecord shiv = worker with { Id = Shiv, BuildCost = [], Gathering = null, CanBuild = false, HalfPlaces = 1 };
        return definitions.With(
            goods: [.. definitions.Goods, new GoodRecord { Id = Scrap }],
            units:
            [
                .. definitions.Units,
                worker with
                {
                    Id = Tinker, BuildCost = [], Weapon = null,
                    Gathering = worker.Gathering! with { Goods = [ShippedGoods.Wood, ShippedGoods.Ore, Scrap] },
                },
                shiv,
                shiv with { Id = Bruiser, BuildCost = Goods(ore: 5, scrap: 6), BuildSeconds = 3f, HalfPlaces = 2 },
            ],
            buildings:
            [
                .. definitions.Buildings,
                definitions.GetBuilding(TestMatches.Hq) with
                {
                    Id = Hq, Housing = HqHousing, Arrivals = new ArrivalRecord(Tinker, 10_000f), DeliveryGood = Scrap,
                },
                plain with { Id = Scrapyard, Cost = Goods(wood: 30, ore: 20), IsAutomaticFactory = true, DeliveryGood = Scrap },
                plain with
                {
                    Id = Shack, Cost = Goods(wood: 20, scrap: 8), MaxHp = 130, Housing = ShackHousing, Arrivals = new ArrivalRecord(Tinker, ShackSeconds),
                },
                plain with
                {
                    Id = Post, Cost = Goods(wood: 15, scrap: 20), MaxHp = 160, WidthCells = 2, DepthCells = 2,
                    WeaponDamage = 1, ShotInterval = 2f, WeaponRange = 9f, WeaponGood = Scrap,
                },
                plain with
                {
                    Id = Pit, Cost = Goods(wood: 30, scrap: 20), Places = 4, Produces = [Bruiser],
                    Retrains =
                    [
                        new RetrainRecord { From = Tinker, To = Shiv, Cost = Goods(scrap: 9), Seconds = PitSeconds },
                        new RetrainRecord { From = Shiv, To = Tinker, Cost = [], Seconds = PitSeconds },
                    ],
                },
            ],
            recipes:
            [
                .. definitions.Recipes,
                new FactoryRecipeRecord { Factory = Scrapyard, OutputGood = Scrap, OutputAmount = 2, CycleSeconds = 4f, Inputs = Goods(wood: 1, ore: 1) },
            ],
            factions:
            [
                .. definitions.Factions,
                new FactionRecord
                {
                    Id = Tinkers,
                    Hq = Hq,
                    Buildings = [Hq, TestMatches.Station, TestMatches.OreStation, Scrapyard, Shack, Post, Pit],
                    OpeningUnits = [new OpeningUnits(Tinker, 2)],
                    OpeningGoods = Goods(wood: 40, ore: 20, scrap: 24),
                    UnitCap = 32,
                    Wreckage = new WreckageRecord
                    {
                        Good = Scrap, Range = ScrapRange, BuildingShare = 0.25f, UnitShare = 0.5f, UnitMinimum = 2, Seconds = ScrapSeconds,
                    },
                },
            ]);
    }

    /// <summary>
    /// A match on 40 m of flat ground without openings: Cyan plays the Tinkers and the rest the Clankers, unless
    /// <paramref name="factions"/> says otherwise; without Fog of war unless <paramref name="fogOfWar"/>.
    /// </summary>
    public static Match OnFlatGround(MatchFormat format = MatchFormat.OneVsOne, bool fogOfWar = false, IReadOnlyList<DefinitionId>? factions = null,
        MatchDefinitions? definitions = null)
    {
        int others = MatchFormats.Sides(format).Count - 1;
        MatchStartSettings settings = new(format, 7)
        {
            FogOfWar = fogOfWar,
            MapSize = new Vector2(40f, 40f),
            Factions = [.. factions ?? [Tinkers, .. Enumerable.Repeat(TestFactions.Clankers, others)]],
        };
        return new Match(settings, definitions ?? AddTo(TestMatches.Definitions()), new DotRecastPathfinder(MapTerrain.CreateFlat(40, 40)));
    }
}
