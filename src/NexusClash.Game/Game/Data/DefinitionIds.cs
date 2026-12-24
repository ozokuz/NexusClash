using System;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Data;

/// <summary>
/// The stable definition id of each Robot and building type, used when Resources are
/// converted to simulation definition records. Ids are written out here, not derived from enum
/// names, so renaming an enum member never changes an id.
/// </summary>
public static class DefinitionIds
{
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

    /// <summary>The building type with id <paramref name="id"/>; false for an id that is not a building's.</summary>
    public static bool TryGetBuildingType(DefinitionId id, out BuildingType building)
    {
        foreach (BuildingType each in Enum.GetValues<BuildingType>())
        {
            if (Of(each) == id)
            {
                building = each;
                return true;
            }
        }

        building = default;
        return false;
    }

    /// <summary>The display name of the Robot or building with id <paramref name="id"/>.</summary>
    public static string DisplayNameOf(DefinitionId id)
    {
        if (TryGetBuildingType(id, out BuildingType building))
        {
            return BuildingCatalog.GetDisplayName(building);
        }

        return id.Value is "worker" or "combat_robot" ? BuildingCatalog.GetRobotDisplayName(RobotTypeOf(id)) : id.Value;
    }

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
}
