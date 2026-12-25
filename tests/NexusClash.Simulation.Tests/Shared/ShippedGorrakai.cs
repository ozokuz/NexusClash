using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// The Gorrakai's part of <see cref="ShippedDefinitions"/>: the content only they use, written out by hand
/// from gorrakai.tres and the Resources it names. They share Wood, Ore and Metal; their Resource Stations are
/// their own, with the numbers of the others'.
/// </summary>
internal static class ShippedGorrakai
{
    public static DefinitionId Id { get; } = new("gorrakai");
    public static DefinitionId Hq { get; } = new("orc_hq");
    public static DefinitionId WoodStation { get; } = new("orc_wood_station");
    public static DefinitionId OreStation { get; } = new("orc_ore_station");
    public static DefinitionId HideTent { get; } = new("hide_tent");
    public static DefinitionId FightingRing { get; } = new("fighting_ring");
    public static DefinitionId Forge { get; } = new("forge");
    public static DefinitionId MootStone { get; } = new("moot_stone");
    public static DefinitionId BoulderTower { get; } = new("boulder_tower");
    public static DefinitionId Worker { get; } = new("orc_worker");
    public static DefinitionId Cleaver { get; } = new("cleaver");
    public static DefinitionId Drummer { get; } = new("drummer");
    public static DefinitionId EliteCleaver { get; } = new("elite_cleaver");
    public static DefinitionId EliteDrummer { get; } = new("elite_drummer");

    /// <summary>Whom what helps "friendly orcs" reaches: all their Units, the Heroes included.</summary>
    public static ValueList<DefinitionId> Orcs => [Worker, Cleaver, Drummer, EliteCleaver, EliteDrummer, ShippedHeroes.Ursha, ShippedHeroes.Skarn];

    public static DefinitionId TearItDown { get; } = new("tear_it_down");
    public static DefinitionId FirstBlood { get; } = new("first_blood");
    public static DefinitionId NobodyFalls { get; } = new("nobody_falls");
    public static DefinitionId HoldTheGround { get; } = new("hold_the_ground");
    public static DefinitionId CallToArms { get; } = new("call_to_arms");
    public static DefinitionId RaiseTheHall { get; } = new("raise_the_hall");

    public static ShippedFaction Content() => new(
        Faction(), Goods(), [.. Units(), .. ShippedHeroes.GorrakaiUnits()], [.. Buildings(), .. ShippedHeroes.GorrakaiBuildings()], Recipes());

    public static FactionRecord Faction() => new()
    {
        Id = Id,
        Hq = Hq,
        Buildings = [WoodStation, OreStation, HideTent, FightingRing, Forge, MootStone, BoulderTower, ShippedHeroes.TuskHall, ShippedHeroes.GreatDrum, Hq],
        OpeningUnits = [new OpeningUnits(Worker, 4)],
        OpeningGoods = ShippedGoods.Of(wood: 50, ore: 30, glory: 6),
        UnitCap = 32,
        Oaths = Oaths(),
        BotPlan = new BotPlanRecord
        {
            Opening = [WoodStation, OreStation, FightingRing, MootStone, Forge],
            StockedFighterCosts = 2,
            CrewReleaseStock = 3,
            SpareHousing = 4,
            AllInAfterSeconds = 900f,
            Expansions =
            [
                new BotExpansionRecord { Building = HideTent, MaxCount = 6, MinStockpile = ShippedGoods.Of(wood: 100) },
            ],
            StaffFirst = [ShippedGoods.Wood],
            ScarceGoods = [new BotScarceGoodRecord { Good = ShippedGoods.Wood, Below = 31, ComparedTo = ShippedGoods.Ore, DonorPenalty = 80f }],
            UnderstaffedDonorPenalty = 200f,
            CargoDonorPenalty = 50f,
        },
    };

    public static OathsRecord Oaths() => new()
    {
        SwornAt = MootStone,
        Good = ShippedGoods.Glory,
        Offers = 3,
        SecondsBetween = 20f,
        BrokenDamageFactor = 0.8f,
        BrokenSeconds = 30f,
        Oaths =
        [
            new OathRecord { Id = TearItDown, Task = OathTask.DestroyBuildings, Count = 1, Seconds = 120f, Reward = 20 },
            new OathRecord { Id = FirstBlood, Task = OathTask.DefeatCombatUnits, Count = 3, Seconds = 90f, Reward = 15 },
            new OathRecord { Id = NobodyFalls, Task = OathTask.LoseNobody, Seconds = 60f, Reward = 12 },
            new OathRecord { Id = HoldTheGround, Task = OathTask.HoldGround, Count = 4, Seconds = 120f, HoldSeconds = 40f, Reward = 15 },
            new OathRecord { Id = CallToArms, Task = OathTask.RetrainFighters, Count = 4, Seconds = 90f, Reward = 8 },
            new OathRecord { Id = RaiseTheHall, Task = OathTask.FinishBuildings, Count = 2, Seconds = 120f, Reward = 8 },
        ],
    };

    public static GoodRecord[] Goods() => [new GoodRecord { Id = ShippedGoods.Glory }];

    public static UnitRecord[] Units() =>
    [
        new UnitRecord
        {
            Id = Worker, MaxHp = 80, Speed = 3.5f, SightRange = 10f, InteractionReach = 1.25f, Radius = 0.25f, CanBuild = true,
            Gathering = new GatheringRecord { Goods = [ShippedGoods.Wood, ShippedGoods.Ore], CarryCapacity = 10, FillSeconds = 8f, UnloadSeconds = 1f },
            Weapon = new WeaponRecord { Damage = 5, Interval = 1f, Range = 1.25f },
        },
        Fighter(Cleaver, hp: 110) with { Weapon = Cleaves(11) },
        Fighter(Drummer, hp: 80) with { Aura = Drums(damage: 1.15f, speed: 1.1f) },
        Fighter(EliteCleaver, hp: 160) with { Weapon = Cleaves(15) },
        Fighter(EliteDrummer, hp: 110) with { Aura = Drums(damage: 1.25f, speed: 1.15f) },
    ];

    public static BuildingRecord[] Buildings() =>
    [
        Building(WoodStation, ShippedGoods.Of(wood: 20, ore: 10), seconds: 6f, hp: 160, cells: 3) with { StationGood = ShippedGoods.Wood },
        Building(OreStation, ShippedGoods.Of(wood: 20, ore: 10), seconds: 6f, hp: 160, cells: 3) with { StationGood = ShippedGoods.Ore },
        Building(HideTent, ShippedGoods.Of(wood: 35), seconds: 10f, hp: 150, cells: 3) with { Housing = 4, Arrivals = new ArrivalRecord(Worker, 90f) },
        Building(FightingRing, ShippedGoods.Of(wood: 45, ore: 25), seconds: 14f, hp: 260, cells: 4) with
        {
            Places = 4,
            Retrains =
            [
                new RetrainRecord { From = Worker, To = Cleaver, Seconds = 16f },
                new RetrainRecord { From = Worker, To = Drummer, Seconds = 16f },
                new RetrainRecord { From = Cleaver, To = Worker, Seconds = 6f },
                new RetrainRecord { From = Drummer, To = Worker, Seconds = 6f },
                new RetrainRecord { From = EliteCleaver, To = Worker, Refund = ShippedGoods.Of(glory: 3), Seconds = 6f },
                new RetrainRecord { From = EliteDrummer, To = Worker, Refund = ShippedGoods.Of(glory: 3), Seconds = 6f },
            ],
        },
        Building(Forge, ShippedGoods.Of(wood: 40, ore: 25), seconds: 12f, hp: 240, cells: 4) with
        {
            IsAutomaticFactory = true, Places = 3, Crew = new CrewRecord { Members = [new CrewMemberRecord(Worker, 0.5f)] },
        },
        Building(MootStone, ShippedGoods.Of(wood: 30, ore: 40), seconds: 12f, hp: 300, cells: 3) with
        {
            MaxPerSide = 1,
            Places = 2,
            Retrains =
            [
                new RetrainRecord { From = Cleaver, To = EliteCleaver, Cost = ShippedGoods.Of(glory: 6), Seconds = 8f },
                new RetrainRecord { From = Drummer, To = EliteDrummer, Cost = ShippedGoods.Of(glory: 6), Seconds = 8f },
            ],
        },
        Building(BoulderTower, ShippedGoods.Of(wood: 35, ore: 25, metal: 4), seconds: 10f, hp: 220, cells: 2) with
        {
            SightRange = 12f, WeaponDamage = 24, ShotInterval = 2.2f, WeaponRange = 9f, WeaponGood = ShippedGoods.Ore,
        },
        Building(Hq, ShippedGoods.Of(wood: 120, ore: 80), seconds: 40f, hp: 800, cells: 4) with
        {
            IsHq = true, MaxPerSide = 2, SightRange = 18f, Housing = 8, Arrivals = new ArrivalRecord(Worker, 50f),
        },
    ];

    public static FactoryRecipeRecord[] Recipes() =>
    [
        new FactoryRecipeRecord
        {
            Factory = Forge, OutputGood = ShippedGoods.Metal, OutputAmount = 2, CycleSeconds = 6f, Inputs = ShippedGoods.Of(wood: 2, ore: 2),
        },
    ];

    private static UnitRecord Fighter(DefinitionId id, int hp) => new()
    {
        Id = id,
        MaxHp = hp,
        Speed = 3.4f,
        SightRange = 10f,
        InteractionReach = 1.25f,
        Radius = 0.25f,
    };

    private static WeaponRecord Cleaves(int damage) =>
        new() { Damage = damage, Interval = 1.1f, Range = 1.25f, PicksTargets = true, WoundedAttackSpeed = 1.5f, Charge = new ChargeRecord(8f, 12f) };

    private static AuraRecord Drums(float damage, float speed) => new()
    {
        Radius = 6f,
        Units = Orcs,
        Effects = [new AuraEffect(UnitConditionKind.DamageDealt, damage), new AuraEffect(UnitConditionKind.MoveSpeed, speed)],
        StandBehind = 3f,
    };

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
    };
}
