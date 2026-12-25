using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// The Elarans' part of <see cref="ShippedDefinitions"/>: the content only they use, written out by
/// hand from elarans.tres and the Resources it names. They share the Resource Stations and every Good but Ammo.
/// </summary>
internal static class ShippedElarans
{
    public static DefinitionId Id { get; } = new("elarans");
    public static DefinitionId Hq { get; } = new("elaran_hq");
    public static DefinitionId House { get; } = new("house");
    public static DefinitionId Barracks { get; } = new("barracks");
    public static DefinitionId Smelter { get; } = new("smelter");
    public static DefinitionId ManaWell { get; } = new("mana_well");
    public static DefinitionId ArcaneTower { get; } = new("arcane_tower");
    public static DefinitionId Worker { get; } = new("human_worker");
    public static DefinitionId Guard { get; } = new("guard");
    public static DefinitionId Mage { get; } = new("mage");

    private static readonly DefinitionId _woodStation = new("wood_station");
    private static readonly DefinitionId _oreStation = new("ore_station");
    private static readonly DefinitionId _crystalStation = new("crystal_station");

    /// <summary>The crew of the factories: they stop without Workers, and each adds half of the full speed.</summary>
    private static readonly CrewRecord _workers = new() { Members = [new CrewMemberRecord(Worker, 0.5f)] };

    public static ShippedFaction Content() => new(
        Faction(), Goods(), [.. Units(), .. ShippedHeroes.ElaranUnits()], [.. Buildings(), .. ShippedHeroes.ElaranBuildings()], Recipes());

    public static FactionRecord Faction() => new()
    {
        Id = Id,
        Hq = Hq,
        Buildings = [_woodStation, _oreStation, _crystalStation, House, Barracks, Smelter, ManaWell, ArcaneTower, ShippedHeroes.CaptainsQuarters, ShippedHeroes.ManaSpire, Hq],
        OpeningUnits = [new OpeningUnits(Worker, 5)],
        OpeningGoods = ShippedGoods.Of(wood: 40, ore: 20, crystal: 8, mana: 24),
        UnitCap = 32,
        BotPlan = new BotPlanRecord
        {
            Opening = [_woodStation, _oreStation, Smelter, _crystalStation, Barracks, ManaWell],
            StockedFighterCosts = 2,
            CrewReleaseStock = 3,
            SpareHousing = 2,
            Expansions =
            [
                // Late in a long match, so that enemies who hold out at home can't do so for ever.
                new BotExpansionRecord { Building = Smelter, MaxCount = 2, MinStockpile = ShippedGoods.Of(wood: 600, ore: 500) },
            ],
            StaffFirst = [ShippedGoods.Crystal],
            ScarceGoods =
            [
                new BotScarceGoodRecord { Good = ShippedGoods.Wood, Below = 41, ComparedTo = ShippedGoods.Ore, DonorPenalty = 80f },
                new BotScarceGoodRecord { Good = ShippedGoods.Crystal, Below = 16, DonorPenalty = 60f },
            ],
            UnderstaffedDonorPenalty = 200f,
            CargoDonorPenalty = 50f,
        },
    };

    public static GoodRecord[] Goods() => [new GoodRecord { Id = ShippedGoods.Mana }];

    public static UnitRecord[] Units() =>
    [
        new UnitRecord
        {
            Id = Worker, MaxHp = 80, Speed = 3.5f, SightRange = 10f, InteractionReach = 1.25f, Radius = 0.25f, CanBuild = true,
            Gathering = new GatheringRecord
            {
                Goods = [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal], CarryCapacity = 10, FillSeconds = 8f, UnloadSeconds = 1f,
            },
            Weapon = new WeaponRecord { Damage = 5, Interval = 1f, Range = 1.25f },
        },
        new UnitRecord
        {
            Id = Guard, MaxHp = 110, Speed = 3.5f, SightRange = 10f, InteractionReach = 1.25f, Radius = 0.25f, ShieldBlockChance = 0.3f,
            Weapon = new WeaponRecord { Damage = 12, Interval = 1f, Range = 1.25f, PicksTargets = true, Charge = new ChargeRecord(8f, 12f) },
        },
        new UnitRecord
        {
            Id = Mage, MaxHp = 80, Speed = 3f, SightRange = 12f, InteractionReach = 1.25f, Radius = 0.25f,
            Weapon = new WeaponRecord { Damage = 24, Interval = 2f, Range = 8f, PicksTargets = true, Magazine = new MagazineRecord(12, ShippedGoods.Mana) },
        },
    ];

    public static BuildingRecord[] Buildings() =>
    [
        Building(House, wood: 30, ore: 10, seconds: 10f, hp: 160, cells: 3) with { Housing = 4, Arrivals = new ArrivalRecord(Worker, 60f) },
        Building(Barracks, wood: 40, ore: 25, seconds: 12f, hp: 240, cells: 4) with
        {
            Places = 4,
            Retrains =
            [
                new RetrainRecord { From = Worker, To = Guard, Cost = ShippedGoods.Of(wood: 10, metal: 6), Seconds = 12f },
                new RetrainRecord { From = Worker, To = Mage, Cost = ShippedGoods.Of(crystal: 4, metal: 6), Seconds = 18f },
                new RetrainRecord { From = Guard, To = Worker, Seconds = 6f },
                new RetrainRecord { From = Mage, To = Worker, Seconds = 6f },
            ],
        },
        Building(Smelter, wood: 40, ore: 25, seconds: 12f, hp: 240, cells: 4) with { IsAutomaticFactory = true, Places = 3, Crew = _workers },
        Building(ManaWell, wood: 40, ore: 25, seconds: 12f, hp: 240, cells: 4) with { IsAutomaticFactory = true, RearmGood = ShippedGoods.Mana, Places = 3, Crew = _workers },
        Building(ArcaneTower, wood: 40, ore: 15, seconds: 10f, hp: 180, cells: 2) with
        {
            SightRange = 12f, WeaponDamage = 20, ShotInterval = 2f, WeaponRange = 9f, WeaponGood = ShippedGoods.Mana,
            Places = 1, Crew = new CrewRecord { EmptySpeed = 1f, Members = [new CrewMemberRecord(Mage, 1f)] },
        },
        Building(Hq, wood: 120, ore: 80, seconds: 40f, hp: 800, cells: 4) with
        {
            IsHq = true, MaxPerSide = 2, SightRange = 18f, Housing = 8, Arrivals = new ArrivalRecord(Worker, 50f),
        },
    ];

    public static FactoryRecipeRecord[] Recipes() =>
    [
        new FactoryRecipeRecord
        {
            Factory = Smelter, OutputGood = ShippedGoods.Metal, OutputAmount = 2, CycleSeconds = 6f, Inputs = ShippedGoods.Of(wood: 2, ore: 2),
        },
        new FactoryRecipeRecord
        {
            Factory = ManaWell, OutputGood = ShippedGoods.Mana, OutputAmount = 8, CycleSeconds = 6f, Inputs = ShippedGoods.Of(crystal: 1),
        },
    ];

    private static BuildingRecord Building(DefinitionId id, int wood, int ore, float seconds, int hp, int cells) => new()
    {
        Id = id,
        Buildable = true,
        Cost = ShippedGoods.Of(wood: wood, ore: ore),
        ConstructionSeconds = seconds,
        MaxHp = hp,
        SightRange = 10f,
        WidthCells = cells,
        DepthCells = cells,
    };
}
