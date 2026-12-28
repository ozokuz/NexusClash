using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// A test-only Faction that gets its Units from Housing, the Villagers: their Longhouse (HQ, Housing 3)
/// brings a Villager every 4 s and each Cottage (Housing 2) one every 6 s, up to 8 Units. They gather
/// Wood and Ore at the Clankers' Stations and can buy no Unit.
/// </summary>
internal static class TestVillagers
{
    public static readonly DefinitionId Villagers = new("test_villagers");
    public static readonly DefinitionId Longhouse = new("test_longhouse");
    public static readonly DefinitionId Cottage = new("test_cottage");
    public static readonly DefinitionId Villager = new("test_villager");

    public const int LonghouseHousing = 3;
    public const int CottageHousing = 2;
    public const int MaxUnits = 8;
    public const float LonghouseSeconds = 4f;
    public const float CottageSeconds = 6f;

    /// <summary><paramref name="definitions"/> with the Villagers as another Faction.</summary>
    public static MatchDefinitions AddTo(MatchDefinitions definitions)
    {
        BuildingRecord station = definitions.GetBuilding(TestMatches.Station);
        return definitions.With(
            units: [.. definitions.Units, definitions.GetUnit(TestMatches.Worker) with { Id = Villager, BuildCost = [] }],
            buildings:
            [
                .. definitions.Buildings,
                definitions.GetBuilding(TestMatches.Hq) with
                {
                    Id = Longhouse, Housing = LonghouseHousing, Arrivals = new ArrivalRecord(Villager, LonghouseSeconds),
                },
                station with
                {
                    Id = Cottage, StationGood = null, Cost = ShippedGoods.Of(wood: 30, ore: 10),
                    Housing = CottageHousing, Arrivals = new ArrivalRecord(Villager, CottageSeconds),
                },
            ],
            factions:
            [
                .. definitions.Factions,
                new FactionRecord
                {
                    Id = Villagers,
                    Hq = Longhouse,
                    Buildings = [TestMatches.Station, TestMatches.OreStation, Cottage, Longhouse],
                    OpeningUnits = [new OpeningUnits(Villager, 2)],
                    OpeningGoods = ShippedGoods.Of(wood: 40, ore: 20),
                    UnitCap = MaxUnits,
                    BotPlan = new BotPlanRecord
                    {
                        Opening = [TestMatches.Station, TestMatches.OreStation],
                        SpareHousing = 1,
                        UnderstaffedDonorPenalty = 200f,
                        CargoDonorPenalty = 50f,
                    },
                },
            ]);
    }

    /// <summary>A 1v1 on 32 m of flat ground without openings or Fog of war: Cyan plays the Villagers, Orange the Clankers.</summary>
    public static Match OnFlatGround(MatchDefinitions? definitions = null)
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7)
        {
            FogOfWar = false,
            MapSize = new Vector2(32f, 32f),
            Factions = [Villagers, TestFactions.Clankers],
        };
        return new Match(settings, definitions ?? AddTo(TestMatches.Definitions()), TestMaps.FlatPathfinder(32, 32));
    }

    /// <summary>A 1v1 on a Standard Map with the shipped definitions and Fog of war, Cyan playing the Villagers and Orange the Clankers, each opening as its Faction does.</summary>
    /// <param name="inOpenCountry">Without the forest (<see cref="OpenCountry"/>).</param>
    public static Match OnGeneratedMap(int seed = 4242, bool inOpenCountry = false)
    {
        GeneratedMap map = TestMaps.Generate(TestMapSettings.Default, seed, inOpenCountry ? OpenCountry.MapRules : TestMapRules.Shipped()).Map
            ?? throw new System.InvalidOperationException($"Seed {seed} made no Map.");
        MatchStartSettings settings = new(MatchFormat.OneVsOne, seed) { Map = map, Factions = [Villagers, TestFactions.Clankers] };
        return new Match(settings, AddTo(inOpenCountry ? OpenCountry.Definitions : ShippedDefinitions.Create()), TestMaps.Pathfinder(map.Terrain));
    }
}
