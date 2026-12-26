using NexusClash.Simulation.Definitions;

namespace NexusClash.Tools;

/// <summary>
/// The ids of the shipped buildings, for the tool scenes and tests that stage a particular one.
/// Game code never names a building: it reads the definition's flags.
/// </summary>
public static class BuildingIds
{
    public static readonly DefinitionId Hq = new("hq");
    public static readonly DefinitionId WoodStation = new("wood_station");
    public static readonly DefinitionId OreStation = new("ore_station");
    public static readonly DefinitionId CrystalStation = new("crystal_station");
    public static readonly DefinitionId MetalFactory = new("metal_factory");
    public static readonly DefinitionId RobotFactory = new("robot_factory");
    public static readonly DefinitionId MunitionsFactory = new("munitions_factory");
    public static readonly DefinitionId Turret = new("turret");
    public static readonly DefinitionId BrokersOffice = new("brokers_office");
    public static readonly DefinitionId WeatherVane = new("weather_vane");
}
