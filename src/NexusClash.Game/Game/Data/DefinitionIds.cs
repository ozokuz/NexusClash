using System;
using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Data;

/// <summary>
/// The stable definition id of each Good, Robot and building type, used when Resources are
/// converted to simulation definition records. Ids are written out here, not derived from enum
/// names, so renaming an enum member never changes an id.
/// </summary>
public static class DefinitionIds
{
    public static DefinitionId Of(GoodType good) => new(good switch
    {
        GoodType.Wood => "wood",
        GoodType.Ore => "ore",
        GoodType.Crystal => "crystal",
        GoodType.Metal => "metal",
        GoodType.Ammo => "ammo",
        _ => throw new ArgumentOutOfRangeException(nameof(good), good, null),
    });

    public static DefinitionId Of(RawResourceType resource) => Of(resource.ToGoodType());

    public static DefinitionId Of(RobotType robot) => new(robot switch
    {
        RobotType.Worker => "worker",
        RobotType.CombatRobot => "combat_robot",
        _ => throw new ArgumentOutOfRangeException(nameof(robot), robot, null),
    });

    /// <summary>The Robot type with id <paramref name="id"/>.</summary>
    public static RobotType RobotTypeOf(DefinitionId id) => id.Value switch
    {
        "worker" => RobotType.Worker,
        "combat_robot" => RobotType.CombatRobot,
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
    };

    public static DefinitionId Of(BuildingType building) => new(building switch
    {
        BuildingType.HQ => "hq",
        BuildingType.WoodStation => "wood_station",
        BuildingType.OreStation => "ore_station",
        BuildingType.CrystalStation => "crystal_station",
        BuildingType.MetalFactory => "metal_factory",
        BuildingType.RobotFactory => "robot_factory",
        BuildingType.MunitionsFactory => "munitions_factory",
        BuildingType.Turret => "turret",
        _ => throw new ArgumentOutOfRangeException(nameof(building), building, null),
    });

    /// <summary>The building type with id <paramref name="id"/>.</summary>
    public static BuildingType BuildingTypeOf(DefinitionId id) => id.Value switch
    {
        "hq" => BuildingType.HQ,
        "wood_station" => BuildingType.WoodStation,
        "ore_station" => BuildingType.OreStation,
        "crystal_station" => BuildingType.CrystalStation,
        "metal_factory" => BuildingType.MetalFactory,
        "robot_factory" => BuildingType.RobotFactory,
        "munitions_factory" => BuildingType.MunitionsFactory,
        "turret" => BuildingType.Turret,
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
    };

    /// <summary>The non-zero amounts in <paramref name="amounts"/>, in Good order.</summary>
    public static ValueList<GoodAmount> AmountsOf(GoodAmounts amounts)
    {
        List<GoodAmount> result = new(5);
        foreach (GoodType good in Enum.GetValues<GoodType>())
        {
            int amount = amounts.Get(good);
            if (amount != 0)
            {
                result.Add(new GoodAmount(Of(good), amount));
            }
        }

        return ValueList.Create<GoodAmount>([.. result]);
    }
}
