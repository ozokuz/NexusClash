using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>The ids of what only the Cinderhoard have; their numbers are in <see cref="ShippedDefinitions"/>.</summary>
internal static class ShippedCinderhoard
{
    public static DefinitionId Id { get; } = new("cinderhoard");
    public static DefinitionId Hq { get; } = new("kobold_hq");
    public static DefinitionId WoodStation { get; } = new("kobold_wood_station");
    public static DefinitionId OreStation { get; } = new("kobold_ore_station");
    public static DefinitionId CrystalStation { get; } = new("kobold_crystal_station");
    public static DefinitionId WarrenHole { get; } = new("warren_hole");
    public static DefinitionId DrillCave { get; } = new("drill_cave");
    public static DefinitionId MeltingPit { get; } = new("melting_pit");
    public static DefinitionId EmberShrine { get; } = new("ember_shrine");
    public static DefinitionId EmberSpitter { get; } = new("ember_spitter");
    public static DefinitionId Worker { get; } = new("kobold_worker");
    public static DefinitionId Spearling { get; } = new("spearling");
    public static DefinitionId EmberPriest { get; } = new("ember_priest");
}
