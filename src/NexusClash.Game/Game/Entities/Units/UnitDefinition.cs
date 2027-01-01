using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Data;
using NexusClash.Heroes;
using NexusClash.Heroes.Effects;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Units;

/// <summary>Editor-authored definition of a Unit: its id, build cost/time, HP, speed, sight, gathering, combat, Magazine, abilities, icon, and optional scene.</summary>
[GlobalClass]
public sealed partial class UnitDefinition : Resource
{
    private string _id = string.Empty;
    private DefinitionId? _definitionId;

    /// <summary>The Unit's stable id in lowercase snake_case, unique in its catalogue. Orders, Replays and LAN name the Unit by it.</summary>
    [Export]
    public string Id
    {
        get => _id;
        set
        {
            _id = value;
            _definitionId = null;
        }
    }

    /// <summary><see cref="Id"/> as the simulation keys it.</summary>
    public DefinitionId DefinitionId => _definitionId ??= new DefinitionId(_id);

    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it is and does; its numbers go in as <see cref="DataText"/> says (<see cref="Describe"/>).</summary>
    [Export] public string Description { get; set; } = string.Empty;
    /// <summary>The amount of each Good, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> BuildCost { get; set; } = new();
    [Export] public float BuildSeconds { get; set; }
    [Export, Paced(PacedBy.Hp)] public int MaxHp { get; set; }
    [Export, Paced(PacedBy.Speed)] public float Speed { get; set; }
    [Export] public float SightRange { get; set; }

    /// <summary>The Unit cap it takes, in half places: 2 for a whole one, 1 when two of its size share one.</summary>
    [Export(PropertyHint.Range, "1,2,1")] public int HalfPlaces { get; set; } = UnitRecord.WholePlace;

    /// <summary>The ids of the Raw resources it gathers; empty when it can't gather.</summary>
    [ExportGroup("Gathering")]
    [Export] public string[] GatherGoods { get; set; } = [];

    /// <summary>The ids of made Goods it gathers as well, in a world whose Deposits hold them.</summary>
    [Export] public string[] SalvageGoods { get; set; } = [];
    [Export] public int CarryCapacity { get; set; }
    [Export] public float FillSeconds { get; set; }
    [Export] public float UnloadSeconds { get; set; }

    /// <summary>True when it can work on Construction sites.</summary>
    [ExportGroup("Building")]
    [Export] public bool CanBuild { get; set; }

    /// <summary>Damage per shot or strike; 0 when it has no weapon.</summary>
    /// <summary>How much of a Good it takes from an enemy building at once; 0 when it can't steal.</summary>
    [ExportGroup("Stealing")]
    [Export] public int StealAmount { get; set; }
    /// <summary>How long it must stand beside the building without being hit first.</summary>
    [Export] public float StealSeconds { get; set; }
    /// <summary>How many Units at most rob one building at once.</summary>
    [Export] public int ThievesPerBuilding { get; set; }

    [ExportGroup("Weapon")]
    [Export, Paced(PacedBy.Damage)] public int WeaponDamage { get; set; }
    [Export] public float AttackInterval { get; set; }
    [Export] public float AttackRange { get; set; }
    /// <summary>How far away it goes for enemies while it picks targets, longer than <see cref="AttackRange"/>, in metres; 0 when it only fights those in range.</summary>
    [Export] public float EngageRange { get; set; }
    /// <summary>How far it goes from where it stood Idle before it gives up and walks back, in metres; needed with an <see cref="EngageRange"/>.</summary>
    [Export] public float EngageLeash { get; set; }
    /// <summary>True when it picks targets by itself, while Idle and on an Attack-move.</summary>
    [Export] public bool PicksTargets { get; set; }
    /// <summary>How many shots its Magazine holds; 0 for a melee weapon, which needs none.</summary>
    [Export] public int MagazineCapacity { get; set; }
    /// <summary>The id of the Good its weapon fires and its Magazine holds; empty without a Magazine.</summary>
    [Export] public string WeaponGood { get; set; } = string.Empty;

    /// <summary>How far around where it lands each shot also hurts, in metres; 0 when a shot hurts only what it hits.</summary>
    [Export] public float BlastRadius { get; set; }
    /// <summary>The share of its bursting shots that land off their mark.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public float ScatterChance { get; set; }
    /// <summary>How far off at most, in metres.</summary>
    [Export] public float ScatterDistance { get; set; }

    /// <summary>True when it shoots without a Magazine, for free, as a ranged Hero does.</summary>
    [Export] public bool FiresFreely { get; set; }

    /// <summary>How many times as fast it attacks with hardly any HP left, rising evenly as it loses HP; 1 when wounds change nothing.</summary>
    [Export(PropertyHint.Range, "1,3,0.05")] public float WoundedAttackSpeed { get; set; } = 1f;

    /// <summary>How much each hit takes out of its target's Magazine; it is lost, not gained.</summary>
    [Export] public int MagazineDrain { get; set; }

    /// <summary>True when it dies as its strike lands. Only for a melee weapon, and not a Hero's.</summary>
    [Export] public bool KillsUser { get; set; }

    /// <summary>The chance that its shield blocks a shot from a Unit or a defence building; 0 without a shield.</summary>
    [ExportGroup("Shield")]
    [Export(PropertyHint.Range, "0,1,0.01")] public float ShieldBlockChance { get; set; }

    /// <summary>How it strengthens the Units near it; null when it doesn't. A Unit with an aura is a Combat unit, with or without a weapon.</summary>
    [ExportGroup("Aura")]
    [Export] public AuraDefinition? Aura { get; set; }

    /// <summary>How near a finished building of its Side must be for it to fight better, in metres; 0 when buildings change nothing.</summary>
    [ExportGroup("Home ground")]
    [Export] public float HomeGroundRadius { get; set; }
    /// <summary>What the damage it deals there is multiplied by.</summary>
    [Export] public float HomeDamageFactor { get; set; } = 1f;
    /// <summary>What the damage it takes there is multiplied by.</summary>
    [Export] public float HomeDamageTakenFactor { get; set; } = 1f;

    /// <summary>A Hero's five abilities: combat Passive, first and second combat, support Passive, support; empty for any other Unit.</summary>
    [ExportGroup("Hero")]
    [Export] public AbilityDefinition[] Abilities { get; set; } = [];

    /// <summary>The id of the Hero this is once that has left its body (<see cref="LeaveBodyDefinition"/>); empty for any other Unit.</summary>
    [Export] public string OnFootOf { get; set; } = string.Empty;

    [ExportGroup("")]
    /// <summary>Its battery, in a Match mode that has them; null for one that never gets tired.</summary>
    [Export] public BatteryDefinition? Battery { get; set; }
    [Export] public float InteractionReach { get; set; }

    /// <summary>The Unit's radius for avoidance, picking and reach, in metres.</summary>
    [Export] public float Radius { get; set; } = 0.25f;

    /// <summary>The Unit's height, which sets how far destinations are sampled onto the navmesh, in metres.</summary>
    [Export] public float Height { get; set; } = 1.4f;
    [Export] public Texture2D? Icon { get; set; }
    [Export] public PackedScene? Scene { get; set; }

    /// <summary>True when it gathers Raw resources and delivers them.</summary>
    public bool CanGather => GatherGoods.Length > 0;

    /// <summary>True when it steals from enemy buildings.</summary>
    public bool CanSteal => StealAmount > 0;

    /// <summary>True when it can attack.</summary>
    public bool HasWeapon => WeaponDamage > 0;

    /// <summary>True when it has a Magazine to Rearm.</summary>
    public bool HasMagazine => HasWeapon && MagazineCapacity > 0;

    /// <summary>True when fighting, or helping those who fight, is its main job; false for a Hero.</summary>
    public bool IsCombatUnit => !IsHero && ((HasWeapon && PicksTargets) || Aura != null);

    /// <summary>True for a Hero, on foot too.</summary>
    public bool IsHero => Abilities.Length > 0 || OnFootOf.Length > 0;

    /// <summary>The Hero's ability in <paramref name="slot"/>; null when it is no Hero.</summary>
    public AbilityDefinition? AbilityIn(AbilitySlot slot) => (int)slot >= 0 && (int)slot < Abilities.Length ? Abilities[(int)slot] : null;

    public GoodAmounts GetBuildCost()
    {
        return AuthoredGoods.ToAmounts(BuildCost);
    }

    /// <summary>The <see cref="Description"/> with its numbers, as they are at the <paramref name="pace"/> of the match.</summary>
    public string Describe(PaceDefinition? pace = null) => DataText.Fill(Description, this, pace == null ? null : pace.AsPlayed);

    public UnitRecord ToRecord() => new()
    {
        Id = DefinitionId,
        BuildCost = GetBuildCost(),
        BuildSeconds = BuildSeconds,
        MaxHp = MaxHp,
        Speed = Speed,
        SightRange = SightRange,
        HalfPlaces = HalfPlaces,
        Gathering = CanGather
            ? new GatheringRecord
            {
                Goods = [.. GatherGoods.Select(good => new DefinitionId(good))],
                Salvages = [.. SalvageGoods.Select(good => new DefinitionId(good))],
                CarryCapacity = CarryCapacity,
                FillSeconds = FillSeconds,
                UnloadSeconds = UnloadSeconds,
            }
            : null,
        Stealing = CanSteal ? new StealingRecord(StealAmount, StealSeconds, ThievesPerBuilding) : null,
        CanBuild = CanBuild,
        Weapon = HasWeapon
            ? new WeaponRecord
            {
                Damage = WeaponDamage,
                Interval = AttackInterval,
                Range = AttackRange,
                PicksTargets = PicksTargets,
                Charge = EngageRange > 0f ? new ChargeRecord(EngageRange, EngageLeash) : null,
                Magazine = HasMagazine ? new MagazineRecord(MagazineCapacity, new DefinitionId(WeaponGood)) : null,
                FiresFreely = FiresFreely,
                Blast = BlastRadius > 0f ? new BlastRecord(BlastRadius, ScatterChance, ScatterDistance) : null,
                WoundedAttackSpeed = WoundedAttackSpeed,
                MagazineDrain = MagazineDrain,
                KillsUser = KillsUser,
            }
            : null,
        Hero = Abilities.Length > 0 ? new HeroRecord([.. Abilities.Select(ability => ability.ToRecord())]) : null,
        ShieldBlockChance = ShieldBlockChance,
        Aura = Aura?.ToRecord(),
        Battery = Battery?.ToRecord(),
        HomeGround = HomeGroundRadius > 0f
            ? new HomeGroundRecord { Radius = HomeGroundRadius, DamageFactor = HomeDamageFactor, DamageTakenFactor = HomeDamageTakenFactor }
            : null,
        InteractionReach = InteractionReach,
        Radius = Radius,
        Height = Height,
    };
}
