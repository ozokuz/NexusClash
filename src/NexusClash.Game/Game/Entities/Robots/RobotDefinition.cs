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

    /// <summary>True for a Worker: it gathers, delivers, builds and fights in melee.</summary>
    [Export] public bool IsWorker { get; set; }

    [Export] public string DisplayName { get; set; } = string.Empty;
    [Export] public string Description { get; set; } = string.Empty;
    /// <summary>The amount of each Good, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> BuildCost { get; set; } = new();
    [Export] public float BuildSeconds { get; set; }
    [Export] public int MaxHp { get; set; }
    [Export] public float Speed { get; set; }
    [Export] public float SightRange { get; set; }
    [Export] public int CarryCapacity { get; set; }
    [Export] public float FillSeconds { get; set; }
    [Export] public float UnloadSeconds { get; set; }
    [Export] public int WeaponDamage { get; set; }
    [Export] public float AttackInterval { get; set; }
    [Export] public float AttackRange { get; set; }
    [Export] public int MagazineCapacity { get; set; }
    /// <summary>The id of the Good its weapon fires and its Magazine holds; empty without a Magazine.</summary>
    [Export] public string WeaponGood { get; set; } = string.Empty;
    [Export] public float InteractionReach { get; set; }

    /// <summary>The Robot's radius for avoidance, picking and reach, in metres.</summary>
    [Export] public float Radius { get; set; } = 0.25f;

    /// <summary>The Robot's height, which sets how far destinations are sampled onto the navmesh, in metres.</summary>
    [Export] public float Height { get; set; } = 1.4f;
    [Export] public Texture2D? Icon { get; set; }
    [Export] public PackedScene? Scene { get; set; }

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
        CarryCapacity = CarryCapacity,
        FillSeconds = FillSeconds,
        UnloadSeconds = UnloadSeconds,
        WeaponDamage = WeaponDamage,
        AttackInterval = AttackInterval,
        AttackRange = AttackRange,
        MagazineCapacity = MagazineCapacity,
        WeaponGood = AuthoredGoods.ToOptionalId(WeaponGood),
        InteractionReach = InteractionReach,
        IsWorker = IsWorker,
        Radius = Radius,
        Height = Height,
    };
}
