using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// The Heroes' part of <see cref="ShippedDefinitions"/>: each Faction's Heroes, their Hero buildings
/// and the Turret Foreman-01 drops, written out by hand from the Resources in Game/Heroes.
/// </summary>
internal static class ShippedHeroes
{
    public static DefinitionId Foreman { get; } = new("foreman_01");
    public static DefinitionId Bulwark { get; } = new("bulwark");
    public static DefinitionId Maren { get; } = new("maren_vale");
    public static DefinitionId Ysolde { get; } = new("ysolde_tarn");
    public static DefinitionId Grizzik { get; } = new("boss_grizzik");
    public static DefinitionId GrizzikOnFoot { get; } = new("boss_grizzik_on_foot");
    public static DefinitionId Fizz { get; } = new("auntie_fizz");
    public static DefinitionId Ursha { get; } = new("warmother_ursha");
    public static DefinitionId Skarn { get; } = new("skarn_one_drum");
    public static DefinitionId SwitchRoom { get; } = new("switch_room");
    public static DefinitionId BlastDock { get; } = new("blast_dock");
    public static DefinitionId CaptainsQuarters { get; } = new("captains_quarters");
    public static DefinitionId ManaSpire { get; } = new("mana_spire");
    public static DefinitionId WalkerShed { get; } = new("walker_shed");
    public static DefinitionId BangHut { get; } = new("bang_hut");
    public static DefinitionId TuskHall { get; } = new("tusk_hall");
    public static DefinitionId GreatDrum { get; } = new("great_drum");
    public static DefinitionId FieldTurret { get; } = new("field_turret");

    private static readonly DefinitionId _robotWorker = new("worker");
    private static readonly DefinitionId _combatRobot = new("combat_robot");
    private static readonly GoodAmounts _clankerRevive = ShippedGoods.Of(crystal: 8, metal: 16);
    private static readonly GoodAmounts _elaranRevive = ShippedGoods.Of(wood: 20, crystal: 8, metal: 12);
    private static readonly GoodAmounts _snaggletoothRevive = ShippedGoods.Of(crystal: 8, scrap: 24);

    public static UnitRecord[] ClankerUnits() =>
    [
        Hero(Foreman, hp: 300, speed: 3.2f, Ranged(damage: 14, interval: 1f, range: 7f),
            Passive("hazard_pay", new WoundedDamageAura(8f, 0.5f, [_robotWorker, _combatRobot])),
            Cast("overclock", 30f, new OverclockBurst(6f, 8f, 1.4f, 1.5f, 0.6f, [_robotWorker, _combatRobot])),
            Cast("drop_turret", 35f, new DeployBuilding(FieldTurret, 20f), AbilityTargeting.Point, 8f),
            Passive("on_schedule", new WorkSpeedAura(10f, 1.25f, [])),
            Cast("double_shift", 60f, new WorkBurst(2f, 15f, 15f), AbilityTargeting.Building, 8f)),
        Hero(Bulwark, hp: 420, speed: 3.2f, Melee(damage: 18, interval: 1.2f),
            Passive("spare_parts", new SalvageAura(8f, 30, [_robotWorker, _combatRobot])),
            Cast("lockdown", 5f, new StandAsWall(3f, 0.75f)) with { Kind = AbilityKind.Active },
            Cast("magnet_pulse", 25f, new MagnetPull(7f, 1.5f, 5f)),
            Passive("load_bearer", new PassiveHauling(3f, 2.5f, 1f, 20)),
            Cast("hold_the_door", 45f, new BraceBuilding(6f), AbilityTargeting.Building, 8f)),
    ];

    public static UnitRecord[] ElaranUnits() =>
    [
        Hero(Maren, hp: 360, speed: 3.5f, Melee(damage: 18, interval: 1f),
            Passive("first_in", new FocusDamage(0.3f, 2.5f)),
            Cast("shield_wall", 30f, new BlockShots(7f, 5f, 0.5f, [ShippedElarans.Guard])),
            Cast("to_arms", 60f, new TemporaryJob(8f, 15f, ShippedElarans.Worker, ShippedElarans.Guard)),
            Passive("many_hats", new RetrainSpeed(1.5f)),
            Cast("many_hands", 30f, new CallBuilders(12f, 4f), AbilityTargeting.Building, 12f)),
        Hero(Ysolde, hp: 280, speed: 3.2f, Ranged(damage: 22, interval: 1.5f, range: 8f),
            Passive("overflow", new FreeShotAura(8f, 0.35f, [ShippedElarans.Mage])),
            Cast("mana_lance", 12f, new PiercingLine(1f, 20, 8f, ShippedGoods.Mana, 12, 3f, 0.5f), AbilityTargeting.Direction),
            Cast("starfall", 30f, new DamageStorm(3f, 4f, 0.5f, 8), AbilityTargeting.Point, 11f),
            Passive("wellspring", new WorkSpeedAura(10f, 1.5f, [ShippedElarans.ManaWell])),
            Cast("open_the_way", 60f, new PortalPair(0.75f, 10f, [1.2f, 1.9f, 2.6f, 3.3f], 12), AbilityTargeting.Point, 20f)),
    ];

    /// <summary>Boss Grizzik, what he is without his walker, and Auntie Fizz.</summary>
    public static UnitRecord[] SnaggletoothUnits() =>
    [
        Hero(Grizzik, hp: 340, speed: 3.2f, Ranged(damage: 14, interval: 1f, range: 6f),
            Passive("bolt_it_on", new PileArmour(ShippedGoods.Scrap, 3f, 3, 150)),
            Cast("shoulder_rockets", 20f, new RocketVolley(4, 30, 3f, 1.5f, 14), AbilityTargeting.Point, 9f),
            Cast("eject", 60f, new LeaveBody(GrizzikOnFoot, 60, 3.5f, new LeapToPoint(12f, OverBuildings: true, OverCliffs: true), ShippedGoods.Scrap, 30), AbilityTargeting.Point, 8f),
            Passive("magpie", new PileMagnet(ShippedGoods.Scrap, 8f, 2f)),
            Cast("kick_it", 60f, new KickCranks(10f, 10f))),
        Hero(GrizzikOnFoot, hp: 120, speed: 3.2f, Ranged(damage: 8, interval: 1f, range: 6f)) with { Hero = null },
        Hero(Fizz, hp: 280, speed: 3.2f, Ranged(damage: 18, interval: 1.5f, range: 7f),
            Passive("rigged", new RiggedBuildings(8f, 4f, 60)),
            Cast("sticky_bomb", 14f, new StickyBomb(3f, 70, 2f, 35), AbilityTargeting.EnemyUnit, 8f),
            Cast("fire_in_the_hole", 20f, new RollingBarrel(14f, 6f, 0.3f, 2.5f, 60), AbilityTargeting.Direction),
            Passive("tidy_bang", new RicherWrecks(ShippedGoods.Scrap, 8f, 2f)),
            Cast("finders_keepers", 30f, new StripSite(ShippedGoods.Scrap, 0.05f, 0.5f), AbilityTargeting.EnemyBuilding, 3f) with { TargetLimits = AbilityTargetLimits.OnlySites }),
    ];

    public static UnitRecord[] GorrakaiUnits() =>
    [
        Hero(Ursha, hp: 400, speed: 3.4f, Melee(damage: 20, interval: 1.1f),
            Passive("witness_me", new DefeatReward(ShippedGoods.Glory, 2, 1, 5)),
            Cast("challenge", 25f, new ChallengeUnit(5f), AbilityTargeting.EnemyUnit, 6f),
            Cast("bloodroar", 60f, new AffectUnits(AffectedUnits.Team, 7f, ShippedGorrakai.Orcs, [new UnitCondition(UnitConditionKind.Undying, 3f)])),
            Passive("oath_keeper", new ShorterOathPenalty(0.5f)),
            Cast("swear_it_loud", 90f, new ChangeOath()) with { Choices = [1f, 2f] }),
        Hero(Skarn, hp: 330, speed: 3.4f, Melee(damage: 15, interval: 1f),
            Passive("rhythm", new Rhythm(12f, 0.2f, 0.4f)),
            Cast("war_beat", 5f, new DrumBeat(8f, 1.4f, ShippedGorrakai.Orcs)) with { Kind = AbilityKind.Active },
            Cast("break_the_beat", 25f, new AffectUnits(AffectedUnits.Enemies, 5f, [], [new UnitCondition(UnitConditionKind.Silenced, 3f)], PushMetres: 4f, PushSpeed: 8f)),
            Passive("work_song", new WorkerSpeedAura(10f, 1.3f)),
            Cast("sound_the_moot", 60f, new CallCombatUnits(10f, 1.3f))),
    ];

    public static BuildingRecord[] GorrakaiBuildings() =>
    [
        Home(TuskHall, Ursha, ShippedGoods.Of(wood: 60, ore: 35, metal: 14), ShippedGoods.Of(metal: 20, glory: 6)),
        Home(GreatDrum, Skarn, ShippedGoods.Of(wood: 60, ore: 35, metal: 14), ShippedGoods.Of(metal: 20, glory: 6)),
    ];

    public static BuildingRecord[] SnaggletoothBuildings() =>
    [
        Home(WalkerShed, Grizzik, ShippedGoods.Of(wood: 50, ore: 25, crystal: 6, scrap: 20), _snaggletoothRevive) with { Crank = ShippedSnaggletooths.Crank },
        Home(BangHut, Fizz, ShippedGoods.Of(wood: 50, ore: 25, crystal: 6, scrap: 20), _snaggletoothRevive) with { Crank = ShippedSnaggletooths.Crank },
    ];

    public static BuildingRecord[] ClankerBuildings() =>
    [
        Home(SwitchRoom, Foreman, ShippedGoods.Of(wood: 50, ore: 30, crystal: 6, metal: 10), _clankerRevive),
        Home(BlastDock, Bulwark, ShippedGoods.Of(wood: 50, ore: 30, crystal: 6, metal: 10), _clankerRevive),
        new BuildingRecord
        {
            Id = FieldTurret, MaxHp = 120, SightRange = 10f, WidthCells = 2, DepthCells = 2,
            WeaponDamage = 12, ShotInterval = 1f, WeaponRange = 9f, Magazine = 16,
        },
    ];

    public static BuildingRecord[] ElaranBuildings() =>
    [
        Home(CaptainsQuarters, Maren, ShippedGoods.Of(wood: 60, ore: 25, crystal: 6, metal: 10), _elaranRevive),
        Home(ManaSpire, Ysolde, ShippedGoods.Of(wood: 60, ore: 25, crystal: 6, metal: 10), _elaranRevive),
    ];

    private static BuildingRecord Home(DefinitionId id, DefinitionId hero, GoodAmounts cost, GoodAmounts revive) => new()
    {
        Id = id,
        Buildable = true,
        Cost = cost,
        ConstructionSeconds = 20f,
        MaxHp = 300,
        SightRange = 12f,
        WidthCells = 4,
        DepthCells = 4,
        Places = 1,
        HeroHome = new HeroHomeRecord(hero, revive),
    };

    private static UnitRecord Hero(DefinitionId id, int hp, float speed, WeaponRecord weapon, params AbilityRecord[] abilities) => new()
    {
        Id = id,
        MaxHp = hp,
        Speed = speed,
        SightRange = 12f,
        InteractionReach = 1.25f,
        Radius = 0.375f,
        Weapon = weapon,
        Hero = new HeroRecord([.. abilities]),
    };

    private static WeaponRecord Ranged(int damage, float interval, float range) => new()
    {
        Damage = damage,
        Interval = interval,
        Range = range,
        PicksTargets = true,
        FiresFreely = true,
    };

    private static WeaponRecord Melee(int damage, float interval) => new()
    {
        Damage = damage,
        Interval = interval,
        Range = 1.4f,
        PicksTargets = true,
        Charge = new ChargeRecord(8f, 12f),
    };

    private static AbilityRecord Passive(string id, AbilityEffect effect) => new() { Id = new DefinitionId(id), Effect = effect };

    private static AbilityRecord Cast(
        string id, float cooldown, AbilityEffect effect, AbilityTargeting targeting = AbilityTargeting.Self, float range = 0f) => new()
        {
            Id = new DefinitionId(id),
            Kind = AbilityKind.Castable,
            CooldownSeconds = cooldown,
            Targeting = targeting,
            CastRange = range,
            Effect = effect,
        };
}
