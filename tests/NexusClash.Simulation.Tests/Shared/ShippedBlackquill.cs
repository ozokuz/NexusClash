using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>The ids of what only the Blackquill have; their numbers are in <see cref="ShippedDefinitions"/>.</summary>
internal static class ShippedBlackquill
{
    public static DefinitionId Id { get; } = new("blackquill");
    public static DefinitionId Hq { get; } = new("crow_hq");
    public static DefinitionId WoodStation { get; } = new("crow_wood_station");
    public static DefinitionId OreStation { get; } = new("crow_ore_station");
    public static DefinitionId CrystalStation { get; } = new("crow_crystal_station");
    public static DefinitionId CrowsNest { get; } = new("crows_nest");
    public static DefinitionId BoardingSchool { get; } = new("boarding_school");
    public static DefinitionId Smithy { get; } = new("smithy");
    public static DefinitionId FencesStall { get; } = new("fences_stall");
    public static DefinitionId HookTower { get; } = new("hook_tower");
    public static DefinitionId Worker { get; } = new("crow_worker");
    public static DefinitionId Pilferer { get; } = new("pilferer");
    public static DefinitionId Hookblade { get; } = new("hookblade");
}
