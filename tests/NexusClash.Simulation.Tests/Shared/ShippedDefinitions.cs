using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// The definition records the game ships (<see cref="ShippedData"/>), so that Bot matches in xUnit play by the shipped
/// numbers. The Map generator's rules are <see cref="TestMapRules"/>. A new Faction is in here, and in the checks on
/// every Faction, once it is in faction_catalog.tres and tools/update_shipped_definitions.py has run.
/// </summary>
internal static class ShippedDefinitions
{
    /// <summary>Every shipped Faction in the order of faction_catalog.tres. The Clankers come first, with what the Factions share.</summary>
    public static IReadOnlyList<ShippedFaction> Factions() => ShippedData.Factions;

    /// <summary>The whole catalogue. A match holds only what its Factions reach of it (<see cref="For"/>).</summary>
    public static MatchDefinitions Create() => new(
        ShippedData.Rules.Rules,
        ShippedData.Rules.BotTuning,
        [.. ShippedData.Factions.SelectMany(faction => faction.Goods)],
        [.. ShippedData.Factions.SelectMany(faction => faction.Units)],
        [.. ShippedData.Factions.SelectMany(faction => faction.Buildings)],
        [.. ShippedData.Factions.SelectMany(faction => faction.Recipes)],
        [.. ShippedData.Factions.Select(faction => faction.Faction)]);

    /// <summary>The definitions a match between <paramref name="factions"/> holds, as the game narrows them; the Clankers' when none is named.</summary>
    public static MatchDefinitions For(params IReadOnlyList<DefinitionId> factions) =>
        Create().ReachableBy(factions, TestMapRules.Shipped().RawResources.Select(resource => resource.Good));
}
