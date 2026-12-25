using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>The ids of what only the Snaggletooths have; their numbers are in <see cref="ShippedDefinitions"/>.</summary>
internal static class ShippedSnaggletooths
{
    public static DefinitionId Id { get; } = new("snaggletooths");
    public static DefinitionId Hq { get; } = new("goblin_hq");
    public static DefinitionId WoodStation { get; } = new("goblin_wood_station");
    public static DefinitionId OreStation { get; } = new("goblin_ore_station");
    public static DefinitionId CrystalStation { get; } = new("goblin_crystal_station");
    public static DefinitionId Hovel { get; } = new("hovel");
    public static DefinitionId FightPit { get; } = new("fight_pit");
    public static DefinitionId ScrapWorkshop { get; } = new("scrap_workshop");
    public static DefinitionId RocketPost { get; } = new("rocket_post");
    public static DefinitionId Worker { get; } = new("goblin_worker");
    public static DefinitionId Stabber { get; } = new("stabber");
    public static DefinitionId Boomer { get; } = new("boomer");
}
