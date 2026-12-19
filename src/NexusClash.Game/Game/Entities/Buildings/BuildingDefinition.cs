using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored definition of a building type: costs, HP, build time, sight, footprint, combat/station stats, preview icon, and optional scene.</summary>
[GlobalClass]
public sealed partial class BuildingDefinition : Resource
{
    [Export] public BuildingType Type { get; set; }
    [Export] public string DisplayName { get; set; } = string.Empty;
    [Export] public string Description { get; set; } = string.Empty;
    [Export] public bool Buildable { get; set; }
    /// <summary>How many of this building (Construction sites included) a Side may have at once; 0 means no limit.</summary>
    [Export] public int MaxPerSide { get; set; }
    [Export] public int WoodCost { get; set; }
    [Export] public int OreCost { get; set; }
    [Export] public float ConstructionSeconds { get; set; }
    [Export] public int MaxHp { get; set; }
    [Export] public float SightRange { get; set; }
    [Export] public Vector2 FootprintSize { get; set; }
    [Export] public bool IsResourceStation { get; set; }
    [Export] public RawResourceType StationResourceType { get; set; }
    [Export] public bool IsAutomaticFactory { get; set; }
    [Export] public bool IsRobotFactory { get; set; }
    [Export] public int WeaponDamage { get; set; }
    [Export] public float ShotInterval { get; set; }
    [Export] public float WeaponRange { get; set; }
    [Export] public Texture2D? PreviewIcon { get; set; }
    [Export] public PackedScene? Scene { get; set; }

    public GoodAmounts GetCost()
    {
        return new GoodAmounts(wood: WoodCost, ore: OreCost);
    }

    public BuildingTuning ToBuildingTuning()
    {
        return new BuildingTuning
        {
            WoodCost = WoodCost,
            OreCost = OreCost,
            ConstructionSeconds = ConstructionSeconds,
            MaxHp = MaxHp,
            SightRange = SightRange
        };
    }

    public BuildingRecord ToRecord() => new()
    {
        Id = DefinitionIds.Of(Type),
        Buildable = Buildable,
        MaxPerSide = MaxPerSide,
        Cost = DefinitionIds.AmountsOf(GetCost()),
        ConstructionSeconds = ConstructionSeconds,
        MaxHp = MaxHp,
        SightRange = SightRange,
        FootprintWidth = FootprintSize.X,
        FootprintDepth = FootprintSize.Y,
        StationGood = IsResourceStation ? DefinitionIds.Of(StationResourceType) : null,
        IsAutomaticFactory = IsAutomaticFactory,
        IsHq = Type == BuildingType.HQ,
        IsRobotFactory = IsRobotFactory,
        IsMunitionsFactory = Type == BuildingType.MunitionsFactory,
        WeaponDamage = WeaponDamage,
        ShotInterval = ShotInterval,
        WeaponRange = WeaponRange,
    };
}
