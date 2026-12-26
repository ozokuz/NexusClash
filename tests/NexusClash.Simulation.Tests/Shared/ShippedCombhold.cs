using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>The ids of what only the Combhold have; their numbers are in <see cref="ShippedDefinitions"/>.</summary>
internal static class ShippedCombhold
{
    public static DefinitionId Id { get; } = new("combhold");
    public static DefinitionId Hq { get; } = new("bee_hq");
    public static DefinitionId WoodStation { get; } = new("bee_wood_station");
    public static DefinitionId OreStation { get; } = new("bee_ore_station");
    public static DefinitionId CrystalStation { get; } = new("bee_crystal_station");
    public static DefinitionId HoneyPress { get; } = new("honey_press");
    public static DefinitionId HexHive { get; } = new("hex_hive");
    public static DefinitionId RoyalYard { get; } = new("royal_yard");
    public static DefinitionId WaxSmelter { get; } = new("wax_smelter");
    public static DefinitionId StingPost { get; } = new("sting_post");
    public static DefinitionId Worker { get; } = new("bee_worker");
    public static DefinitionId Stinger { get; } = new("stinger");
    public static DefinitionId DroneGuard { get; } = new("drone_guard");
}
