using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// One shipped Faction and the records it adds to the catalogue, in the catalogue's order: its own
/// Goods, Units, buildings and recipes, its Heroes' included, without what an earlier Faction lists.
/// </summary>
internal sealed record ShippedFaction(
    FactionRecord Faction,
    GoodRecord[] Goods,
    UnitRecord[] Units,
    BuildingRecord[] Buildings,
    FactoryRecipeRecord[] Recipes);
