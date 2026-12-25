using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// The Snaggletooths' part of <see cref="ShippedDefinitions"/>: the content only they use, written out by
/// hand from snaggletooths.tres and the Resources it names. They share the Raw resources; their Resource Stations are their own, with the numbers of the others'.
/// </summary>
internal static class ShippedSnaggletooths
{
    public static DefinitionId Id { get; } = new("snaggletooths");
    public static DefinitionId Hq { get; } = new("goblin_hq");
    public static DefinitionId WoodStation { get; } = new("goblin_wood_station");
    public static DefinitionId OreStation { get; } = new("goblin_ore_station");
    public static DefinitionId CrystalStation { get; } = new("goblin_crystal_station");
    public static DefinitionId Hovel { get; } = new("hovel");
    public static DefinitionId FightPit { get; } = new("fight_pit");
    public static DefinitionId ScrapWorkshop { get; } = new("scrap_workshop");
    public static DefinitionId RocketPost { get; } = new("rocket_post");
    public static DefinitionId Worker { get; } = new("goblin_worker");
    public static DefinitionId Stabber { get; } = new("stabber");
    public static DefinitionId Boomer { get; } = new("boomer");

    /// <summary>What Cranking any building but the HQ and the Stations does.</summary>
    public static CrankRecord Crank { get; } = new() { WorkFactor = 2f, HpShareLostPerSecond = 0.03f, BlastDamage = 40, BlastRadius = 3f };

    public static ShippedFaction Content() => new(
        Faction(), Goods(), [.. Units(), .. ShippedHeroes.SnaggletoothUnits()], [.. Buildings(), .. ShippedHeroes.SnaggletoothBuildings()], Recipes());

    public static FactionRecord Faction() => new()
    {
        Id = Id,
        Hq = Hq,
        Buildings = [WoodStation, OreStation, CrystalStation, Hovel, FightPit, ScrapWorkshop, RocketPost, ShippedHeroes.WalkerShed, ShippedHeroes.BangHut, Hq],
        OpeningUnits = [new OpeningUnits(Worker, 4)],
        OpeningGoods = ShippedGoods.Of(wood: 40, ore: 20, crystal: 8, scrap: 28),
        UnitCap = 32,
        Wreckage = new WreckageRecord { Good = ShippedGoods.Scrap, Range = 10f, BuildingShare = 0.25f, UnitShare = 0.5f, UnitMinimum = 2, Seconds = 120f },
        BotPlan = new BotPlanRecord
        {
            Opening = [WoodStation, OreStation, FightPit, ScrapWorkshop, CrystalStation],
            StockedFighterCosts = 4,
            CrewReleaseStock = 4,
            SpareHousing = 7,
            AllInAfterSeconds = 900f,
            Expansions =
            [
                new BotExpansionRecord { Building = ScrapWorkshop, MaxCount = 2, MinStockpile = ShippedGoods.Of(wood: 50, ore: 40) },
                // Late in a long match, so that two of them with Heroes at home don't hold each other off for ever.
                new BotExpansionRecord { Building = ScrapWorkshop, MaxCount = 3, MinStockpile = ShippedGoods.Of(wood: 600, ore: 500) },
                // Back from heavy losses: Wood it can't spend otherwise brings goblins sooner.
                new BotExpansionRecord { Building = Hovel, MaxCount = 6, MinStockpile = ShippedGoods.Of(wood: 300) },
            ],
            StaffFirst = [ShippedGoods.Crystal],
            ScarceGoods =
            [
                new BotScarceGoodRecord { Good = ShippedGoods.Wood, Below = 31, ComparedTo = ShippedGoods.Ore, DonorPenalty = 80f },
                new BotScarceGoodRecord { Good = ShippedGoods.Crystal, Below = 12, DonorPenalty = 60f },
            ],
            UnderstaffedDonorPenalty = 200f,
            CargoDonorPenalty = 50f,
        },
    };

    public static GoodRecord[] Goods() => [new GoodRecord { Id = ShippedGoods.Scrap }];

    public static UnitRecord[] Units() =>
    [
        new UnitRecord
        {
            Id = Worker, MaxHp = 80, Speed = 3.5f, SightRange = 10f, InteractionReach = 1.25f, Radius = 0.25f, CanBuild = true,
            Gathering = new GatheringRecord
            {
                Goods = [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal, ShippedGoods.Scrap], CarryCapacity = 10, FillSeconds = 8f, UnloadSeconds = 1f,
            },
            Weapon = new WeaponRecord { Damage = 5, Interval = 1f, Range = 1.25f },
        },
        new UnitRecord
        {
            Id = Stabber, MaxHp = 50, Speed = 4f, SightRange = 10f, InteractionReach = 1.25f, Radius = 0.25f, HalfPlaces = 1,
            Weapon = new WeaponRecord { Damage = 7, Interval = 0.8f, Range = 1.25f, PicksTargets = true, Charge = new ChargeRecord(8f, 12f) },
        },
        new UnitRecord
        {
            Id = Boomer, MaxHp = 75, Speed = 3f, SightRange = 12f, InteractionReach = 1.25f, Radius = 0.25f,
            Weapon = new WeaponRecord
            {
                Damage = 24, Interval = 2.5f, Range = 8f, PicksTargets = true, Magazine = new MagazineRecord(8, ShippedGoods.Scrap),
                Blast = new BlastRecord(1f, 0.25f, 1.5f),
            },
        },
    ];

    public static BuildingRecord[] Buildings() =>
    [
        Station(WoodStation, ShippedGoods.Wood, wood: 20, ore: 10, seconds: 6f),
        Station(OreStation, ShippedGoods.Ore, wood: 20, ore: 10, seconds: 6f),
        Station(CrystalStation, ShippedGoods.Crystal, wood: 30, ore: 15, seconds: 8f),
        Building(Hovel, ShippedGoods.Of(wood: 20, scrap: 8), seconds: 8f, hp: 130, cells: 3) with { Housing = 4, Arrivals = new ArrivalRecord(Worker, 60f) },
        Building(FightPit, ShippedGoods.Of(wood: 30, scrap: 20), seconds: 12f, hp: 220, cells: 4) with
        {
            Places = 4,
            Retrains =
            [
                new RetrainRecord { From = Worker, To = Stabber, Cost = ShippedGoods.Of(scrap: 4), Seconds = 8f },
                new RetrainRecord { From = Worker, To = Boomer, Cost = ShippedGoods.Of(crystal: 4, scrap: 6), Seconds = 18f },
                new RetrainRecord { From = Stabber, To = Worker, Seconds = 6f },
                new RetrainRecord { From = Boomer, To = Worker, Seconds = 6f },
            ],
        },
        Building(ScrapWorkshop, ShippedGoods.Of(wood: 30, ore: 20), seconds: 10f, hp: 220, cells: 4) with
        {
            IsAutomaticFactory = true, DeliveryGood = ShippedGoods.Scrap, RearmGood = ShippedGoods.Scrap,
            Places = 3, Crew = new CrewRecord { Members = [new CrewMemberRecord(Worker, 0.5f)] },
        },
        Building(RocketPost, ShippedGoods.Of(wood: 15, scrap: 20), seconds: 8f, hp: 160, cells: 2) with
        {
            SightRange = 12f, WeaponDamage = 18, ShotInterval = 1.8f, WeaponRange = 9f, WeaponGood = ShippedGoods.Scrap, WeaponBlast = new BlastRecord(1f),
        },
        Building(Hq, ShippedGoods.Of(wood: 120, ore: 80), seconds: 40f, hp: 800, cells: 4) with
        {
            IsHq = true, MaxPerSide = 2, SightRange = 18f, Housing = 8, Arrivals = new ArrivalRecord(Worker, 50f), DeliveryGood = ShippedGoods.Scrap, Crank = null,
        },
    ];

    public static FactoryRecipeRecord[] Recipes() =>
    [
        new FactoryRecipeRecord
        {
            Factory = ScrapWorkshop, OutputGood = ShippedGoods.Scrap, OutputAmount = 3, CycleSeconds = 6.5f, Inputs = ShippedGoods.Of(wood: 1, ore: 1),
        },
    ];

    private static BuildingRecord Station(DefinitionId id, DefinitionId good, int wood, int ore, float seconds) =>
        Building(id, ShippedGoods.Of(wood: wood, ore: ore), seconds, hp: 160, cells: 3) with { StationGood = good, Crank = null };

    private static BuildingRecord Building(DefinitionId id, GoodAmounts cost, float seconds, int hp, int cells) => new()
    {
        Id = id,
        Buildable = true,
        Cost = cost,
        ConstructionSeconds = seconds,
        MaxHp = hp,
        SightRange = 10f,
        WidthCells = cells,
        DepthCells = cells,
        Crank = Crank,
    };
}
