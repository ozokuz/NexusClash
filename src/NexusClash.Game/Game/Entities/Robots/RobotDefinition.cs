using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Robots;

/// <summary>Editor-authored definition of a Robot: its id, build cost/time, HP, speed, sight, gathering, combat, Magazine, icon, and optional scene.</summary>
[GlobalClass]
public sealed partial class RobotDefinition : Resource
{
    private string _id = string.Empty;
    private DefinitionId? _definitionId;

    /// <summary>The Robot's stable id in lowercase snake_case, unique in its catalogue. Orders, Replays and LAN name the Robot by it.</summary>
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
    [Export] public string Description { get; set; } = string.Empty;
    /// <summary>The amount of each Good, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> BuildCost { get; set; } = new();
    [Export] public float BuildSeconds { get; set; }
    [Export] public int MaxHp { get; set; }
    [Export] public float Speed { get; set; }
    [Export] public float SightRange { get; set; }

    /// <summary>The ids of the Raw resources it gathers; empty when it can't gather.</summary>
    [ExportGroup("Gathering")]
    [Export] public string[] GatherGoods { get; set; } = [];
    [Export] public int CarryCapacity { get; set; }
    [Export] public float FillSeconds { get; set; }
    [Export] public float UnloadSeconds { get; set; }

    /// <summary>True when it can work on Construction sites.</summary>
    [ExportGroup("Building")]
    [Export] public bool CanBuild { get; set; }

    /// <summary>Damage per shot or strike; 0 when it has no weapon.</summary>
    [ExportGroup("Weapon")]
    [Export] public int WeaponDamage { get; set; }
    [Export] public float AttackInterval { get; set; }
    [Export] public float AttackRange { get; set; }
    /// <summary>True when it picks targets by itself, while Idle and on an Attack-move.</summary>
    [Export] public bool PicksTargets { get; set; }
    /// <summary>How many shots its Magazine holds; 0 for a melee weapon, which needs none.</summary>
    [Export] public int MagazineCapacity { get; set; }
    /// <summary>The id of the Good its weapon fires and its Magazine holds; empty without a Magazine.</summary>
    [Export] public string WeaponGood { get; set; } = string.Empty;

    [ExportGroup("")]
    [Export] public float InteractionReach { get; set; }

    /// <summary>The Robot's radius for avoidance, picking and reach, in metres.</summary>
    [Export] public float Radius { get; set; } = 0.25f;

    /// <summary>The Robot's height, which sets how far destinations are sampled onto the navmesh, in metres.</summary>
    [Export] public float Height { get; set; } = 1.4f;
    [Export] public Texture2D? Icon { get; set; }
    [Export] public PackedScene? Scene { get; set; }

    /// <summary>True when it gathers Raw resources and delivers them.</summary>
    public bool CanGather => GatherGoods.Length > 0;

    /// <summary>True when it can attack.</summary>
    public bool HasWeapon => WeaponDamage > 0;

    /// <summary>True when it has a Magazine to Rearm.</summary>
    public bool HasMagazine => HasWeapon && MagazineCapacity > 0;

    public GoodAmounts GetBuildCost()
    {
        return AuthoredGoods.ToAmounts(BuildCost);
    }

    public RobotRecord ToRecord() => new()
    {
        Id = DefinitionId,
        BuildCost = GetBuildCost(),
        BuildSeconds = BuildSeconds,
        MaxHp = MaxHp,
        Speed = Speed,
        SightRange = SightRange,
        Gathering = CanGather
            ? new GatheringRecord
            {
                Goods = [.. GatherGoods.Select(good => new DefinitionId(good))],
                CarryCapacity = CarryCapacity,
                FillSeconds = FillSeconds,
                UnloadSeconds = UnloadSeconds,
            }
            : null,
        CanBuild = CanBuild,
        Weapon = HasWeapon
            ? new WeaponRecord
            {
                Damage = WeaponDamage,
                Interval = AttackInterval,
                Range = AttackRange,
                PicksTargets = PicksTargets,
                Magazine = HasMagazine ? new MagazineRecord(MagazineCapacity, new DefinitionId(WeaponGood)) : null,
            }
            : null,
        InteractionReach = InteractionReach,
        Radius = Radius,
        Height = Height,
    };
}
