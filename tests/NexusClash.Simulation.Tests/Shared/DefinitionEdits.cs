using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Match definitions built from others with some of their lists or rules replaced.</summary>
internal static class DefinitionEdits
{
    /// <summary><paramref name="from"/> with every list given here in place of its own.</summary>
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
        recipes ?? from.Recipes,
        factions ?? from.Factions,
        modes ?? from.Modes,
        environments ?? from.Environments);

    /// <summary><paramref name="from"/> with its first Faction, the one a match plays by default, changed by <paramref name="change"/>.</summary>
    public static MatchDefinitions WithFaction(this MatchDefinitions from, System.Func<FactionRecord, FactionRecord> change) =>
        from.With(factions: [change(from.Factions[0]), .. from.Factions.Skip(1)]);
}
