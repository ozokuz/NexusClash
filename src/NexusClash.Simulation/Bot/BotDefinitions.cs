using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Bot;

/// <summary>The Goods, buildings and Robots the Bot's build order names, by their stable definition ids.</summary>
internal static class BotDefinitions
{
    public static readonly DefinitionId Wood = new("wood");
    public static readonly DefinitionId Ore = new("ore");
    public static readonly DefinitionId Crystal = new("crystal");
    public static readonly DefinitionId Metal = new("metal");
    public static readonly DefinitionId Ammo = new("ammo");
    public static readonly DefinitionId Hq = new("hq");
    public static readonly DefinitionId WoodStation = new("wood_station");
    public static readonly DefinitionId OreStation = new("ore_station");
    public static readonly DefinitionId CrystalStation = new("crystal_station");
    public static readonly DefinitionId MetalFactory = new("metal_factory");
    public static readonly DefinitionId RobotFactory = new("robot_factory");
    public static readonly DefinitionId MunitionsFactory = new("munitions_factory");
    public static readonly DefinitionId Turret = new("turret");
    public static readonly DefinitionId Worker = new("worker");
    public static readonly DefinitionId CombatRobot = new("combat_robot");

    /// <summary>The Resource Station that gathers <paramref name="good"/>.</summary>
    public static DefinitionId StationFor(RawResourceType good) => good switch
    {
        RawResourceType.Ore => OreStation,
        RawResourceType.Crystal => CrystalStation,
        _ => WoodStation,
    };
}
