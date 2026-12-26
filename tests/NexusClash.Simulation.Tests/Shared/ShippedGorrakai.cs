using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>The ids of what only the Gorrakai have; their numbers are in <see cref="ShippedDefinitions"/>.</summary>
internal static class ShippedGorrakai
{
    public static DefinitionId Id { get; } = new("gorrakai");
    public static DefinitionId Hq { get; } = new("orc_hq");
    public static DefinitionId WoodStation { get; } = new("orc_wood_station");
    public static DefinitionId OreStation { get; } = new("orc_ore_station");
    public static DefinitionId HideTent { get; } = new("hide_tent");
    public static DefinitionId FightingRing { get; } = new("fighting_ring");
    public static DefinitionId Forge { get; } = new("forge");
    public static DefinitionId MootStone { get; } = new("moot_stone");
    public static DefinitionId BoulderTower { get; } = new("boulder_tower");
    public static DefinitionId Worker { get; } = new("orc_worker");
    public static DefinitionId Cleaver { get; } = new("cleaver");
    public static DefinitionId Drummer { get; } = new("drummer");
    public static DefinitionId EliteCleaver { get; } = new("elite_cleaver");
    public static DefinitionId EliteDrummer { get; } = new("elite_drummer");

    public static DefinitionId TearItDown { get; } = new("tear_it_down");
    public static DefinitionId FirstBlood { get; } = new("first_blood");
    public static DefinitionId NobodyFalls { get; } = new("nobody_falls");
    public static DefinitionId HoldTheGround { get; } = new("hold_the_ground");
    public static DefinitionId CallToArms { get; } = new("call_to_arms");
    public static DefinitionId RaiseTheHall { get; } = new("raise_the_hall");
}
