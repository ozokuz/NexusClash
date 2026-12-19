using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Robots;

/// <summary>Editor-authored definition of a Robot type: build cost/time, HP, speed, sight, gathering, combat, Magazine, icon, and optional scene.</summary>
[GlobalClass]
public sealed partial class RobotDefinition : Resource
{
    [Export] public RobotType Type { get; set; }
    [Export] public string DisplayName { get; set; } = string.Empty;
    [Export] public string Description { get; set; } = string.Empty;
    [Export] public int WoodCost { get; set; }
    [Export] public int OreCost { get; set; }
    [Export] public int CrystalCost { get; set; }
    [Export] public int MetalCost { get; set; }
    [Export] public int AmmoCost { get; set; }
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
    [Export] public float InteractionReach { get; set; }

    /// <summary>The Robot's radius for avoidance, picking and reach, in metres.</summary>
    [Export] public float Radius { get; set; } = 0.45f;

    /// <summary>The Robot's height, which sets how far destinations are sampled onto the navmesh, in metres.</summary>
    [Export] public float Height { get; set; } = 1.4f;
    [Export] public Texture2D? Icon { get; set; }
    [Export] public PackedScene? Scene { get; set; }

    public GoodAmounts GetBuildCost()
    {
        return new GoodAmounts(wood: WoodCost, ore: OreCost, crystal: CrystalCost, metal: MetalCost, ammo: AmmoCost);
    }

    public RobotRecord ToRecord() => new()
    {
        Id = DefinitionIds.Of(Type),
        BuildCost = DefinitionIds.AmountsOf(GetBuildCost()),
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
        InteractionReach = InteractionReach,
        IsWorker = Type == RobotType.Worker,
        Radius = Radius,
        Height = Height,
    };
}
