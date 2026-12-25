using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>The ids of what only the Elarans have; their numbers are in <see cref="ShippedDefinitions"/>.</summary>
internal static class ShippedElarans
{
    public static DefinitionId Id { get; } = new("elarans");
    public static DefinitionId Hq { get; } = new("elaran_hq");
    public static DefinitionId House { get; } = new("house");
    public static DefinitionId Barracks { get; } = new("barracks");
    public static DefinitionId Smelter { get; } = new("smelter");
    public static DefinitionId ManaWell { get; } = new("mana_well");
    public static DefinitionId ArcaneTower { get; } = new("arcane_tower");
    public static DefinitionId Worker { get; } = new("human_worker");
    public static DefinitionId Guard { get; } = new("guard");
    public static DefinitionId Mage { get; } = new("mage");
}
