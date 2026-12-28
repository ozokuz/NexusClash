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
        [.. ShippedData.Factions.SelectMany(faction => faction.Goods), .. ShippedData.Rules.Goods],
        [.. ShippedData.Factions.SelectMany(faction => faction.Units), .. ShippedData.Rules.Units],
        [.. Buildings()],
        [.. ShippedData.Factions.SelectMany(faction => faction.Recipes), .. ShippedData.Rules.Recipes],
        [.. ShippedData.Factions.Select(faction => faction.Faction)],
        ShippedData.Rules.Modes,
        ShippedData.Rules.Environments);

    /// <summary>The definitions a match between <paramref name="factions"/> holds, as the game narrows them; the Clankers' when none is named.</summary>
    public static MatchDefinitions For(params IReadOnlyList<DefinitionId> factions) =>
        Create().ReachableBy(factions, ShippedData.Rules.Environments[0].RawResources.Select(resource => resource.Good));

    public static UnitRecord Unit(DefinitionId id) => ShippedData.Factions.SelectMany(faction => faction.Units).Concat(ShippedData.Rules.Units).Single(unit => unit.Id == id);

    public static BuildingRecord Building(DefinitionId id) => Buildings().Single(building => building.Id == id);

    /// <summary>The recipe a Faction's <paramref name="factory"/> runs anywhere in the default Match mode.</summary>
    public static FactoryRecipeRecord Recipe(DefinitionId factory) => ShippedData.Factions.SelectMany(faction => faction.Recipes).Single(recipe => recipe.Factory == factory && recipe.OnDeposit == null);

    /// <summary>What <paramref name="hero"/>'s ability that does a <typeparamref name="T"/> does, with its numbers.</summary>
    public static T Effect<T>(DefinitionId hero)
        where T : AbilityEffect => Unit(hero).Hero!.EffectOf<T>()!;

    /// <summary><paramref name="hero"/>'s ability in <paramref name="slot"/>.</summary>
    public static AbilityRecord Ability(DefinitionId hero, AbilitySlot slot) => Unit(hero).Hero!.AbilityIn(slot)!;

    /// <summary>How <paramref name="unit"/> becomes a <paramref name="job"/> in <paramref name="building"/>.</summary>
    public static RetrainRecord Retrain(DefinitionId building, DefinitionId unit, DefinitionId job) =>
        Building(building).Retrains.Single(change => change.From == unit && change.To == job);

    private static IEnumerable<BuildingRecord> Buildings() =>
        ShippedData.Factions.SelectMany(faction => faction.Buildings).Concat(ShippedData.Rules.Buildings);
}
