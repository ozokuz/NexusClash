using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Match definitions built from others with some of their lists or rules replaced.</summary>
internal static class DefinitionEdits
{
    /// <summary><paramref name="from"/> with every list given here in place of its own. Other Match modes take with them the recipes and Deposits only the old ones had.</summary>
    public static MatchDefinitions With(
        this MatchDefinitions from,
        MatchRulesRecord? rules = null,
        IReadOnlyList<GoodRecord>? goods = null,
        IReadOnlyList<UnitRecord>? units = null,
        IReadOnlyList<BuildingRecord>? buildings = null,
        IReadOnlyList<FactoryRecipeRecord>? recipes = null,
        IReadOnlyList<FactionRecord>? factions = null,
        BotTuningRecord? botTuning = null,
        IReadOnlyList<MatchModeRecord>? modes = null,
        IReadOnlyList<EnvironmentRecord>? environments = null) => new(
        rules ?? from.Rules,
        botTuning ?? from.BotTuning,
        goods ?? from.Goods,
        units ?? from.Units,
        buildings ?? from.Buildings,
        recipes ?? (modes == null ? from.Recipes : InModes(from.Recipes, modes)),
        factions ?? from.Factions,
        modes ?? from.Modes,
        environments ?? (modes == null ? from.Environments : InModes(from.Environments, modes)));

    /// <summary><paramref name="from"/> with its first Faction, the one a match plays by default, changed by <paramref name="change"/>.</summary>
    public static MatchDefinitions WithFaction(this MatchDefinitions from, System.Func<FactionRecord, FactionRecord> change) =>
        from.With(factions: [change(from.Factions[0]), .. from.Factions.Skip(1)]);

    /// <summary>The <paramref name="recipes"/> that <paramref name="modes"/> have, naming none that isn't among them.</summary>
    private static FactoryRecipeRecord[] InModes(IReadOnlyList<FactoryRecipeRecord> recipes, IReadOnlyList<MatchModeRecord> modes) =>
    [
        .. recipes.Where(recipe => modes.Any(recipe.IsPartOf))
            .Select(recipe => recipe with { Modes = [.. recipe.Modes.Where(id => modes.Any(mode => mode.Id == id))] }),
    ];

    /// <summary>The <paramref name="environments"/> with what is their own only for <paramref name="modes"/>, and no Storm where what keeps people safe from it, or the ground it floods, went with the others.</summary>
    private static EnvironmentRecord[] InModes(IReadOnlyList<EnvironmentRecord> environments, IReadOnlyList<MatchModeRecord> modes) =>
        [.. environments.Select(world => world with { Modes = [.. world.Modes.Where(own => modes.Any(mode => mode.Id == own.Mode))] }).Select(world => world.HasShelterFromItsStorm() && world.HasGroundForItsFlood() ? world : world with { Storm = null })];

    private static bool HasShelterFromItsStorm(this EnvironmentRecord world) => (world.Storm?.Hazards ?? [])
        .All(hazard => hazard.CoveredBy is not DefinitionId kind || world.Covers.Concat(world.Modes.SelectMany(mode => mode.Covers)).Any(cover => cover.Id == kind));

    private static bool HasGroundForItsFlood(this EnvironmentRecord world) => (world.Storm?.Hazards ?? [])
        .All(hazard => hazard.Flood == null || world.TimedGround != null || world.Modes.Any(mode => mode.TimedGround != null));
}
