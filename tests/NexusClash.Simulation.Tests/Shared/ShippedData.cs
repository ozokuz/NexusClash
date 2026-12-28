using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// What the game ships besides its Factions: the Map generator's rules are those of a 1v1 match in the first Environment, and the Factions are in
/// catalogue order. <see cref="Goods"/>, <see cref="Units"/>, <see cref="Buildings"/> and <see cref="Recipes"/> are what no Faction uses by itself in the
/// default Match mode: what comes with a Map, a mode or a Faction still to be made. They come after every Faction's in the catalogue.
/// </summary>
internal sealed record ShippedRules(
    DefinitionId[] Factions, GoodRecord[] Goods, UnitRecord[] Units, BuildingRecord[] Buildings, FactoryRecipeRecord[] Recipes, MatchModeRecord[] Modes, EnvironmentRecord[] Environments, MatchRulesRecord Rules, BotTuningRecord BotTuning, MapSettings StandardMap, MapGenerationRules MapRules, ShippedFill[] UnlistedFills);

/// <summary>A fill that is ready for <paramref name="Environment"/> but not listed there yet, for one Match mode or, without one, for those the Environment has no Raw resources of its own for.</summary>
internal sealed record ShippedFill(DefinitionId Environment, DefinitionId? Mode, FillRecord Fill);

/// <summary>
/// The files in Shared/ShippedData: every shipped number, generated from the game's Resources with
/// <c>uv run tools/update_shipped_definitions.py</c>. Never edit them by hand. rules.json holds a
/// <see cref="ShippedRules"/> and each other file one Faction's <see cref="ShippedFaction"/>.
/// </summary>
internal static class ShippedData
{
    private const string RulesFile = "rules.json";

    /// <summary>What the .csproj files put before the names of the embedded files.</summary>
    private const string Prefix = "ShippedData/";

    private static readonly Lazy<(ShippedRules Rules, ShippedFaction[] Factions)> _all = new(() => Parse(Files()));

    public static ShippedRules Rules => _all.Value.Rules;

    /// <summary>Every shipped Faction, in the order of faction_catalog.tres.</summary>
    public static IReadOnlyList<ShippedFaction> Factions => _all.Value.Factions;

    /// <summary>The text of every file, by name.</summary>
    public static Dictionary<string, string> Files()
    {
        var assembly = Assembly.GetExecutingAssembly();
        Dictionary<string, string> files = [];
        foreach (string name in assembly.GetManifestResourceNames().Where(name => name.StartsWith(Prefix, StringComparison.Ordinal)))
        {
            using StreamReader reader = new(assembly.GetManifestResourceStream(name)!);
            files[name[Prefix.Length..]] = reader.ReadToEnd().ReplaceLineEndings("\n");
        }

        return files;
    }

    /// <summary>
    /// The files for what the game ships. Each record goes to the first Faction that can use it, and a Good, Unit, building or
    /// recipe that none can use to rules.json. Throws when any other record is left over or the files don't read back as exactly the same, so a file is never quietly wrong.
    /// </summary>
    public static Dictionary<string, string> Generate(MatchDefinitions shipped, MapGenerationRules mapRules, MapSettings standardMap, ShippedFill[] unlistedFills)
    {
        HashSet<DefinitionId> goods = [], units = [], buildings = [], recipes = [];
        List<ShippedFaction> factions = [];
        foreach (FactionRecord faction in shipped.Factions)
        {
            // Without the Map's: the Raw resources of an Environment are no Faction's own.
            MatchDefinitions used = shipped.ReachableBy([faction.Id], []);
            // From the whole catalogue: a match narrows a building's crew to its own Factions.
            BuildingRecord[] ownBuildings = [.. shipped.Buildings.Where(building => used.Buildings.Any(other => other.Id == building.Id) && buildings.Add(building.Id))];
            factions.Add(new ShippedFaction(
                faction,
                [.. used.Goods.Where(good => goods.Add(good.Id))],
                // From the whole catalogue: a match narrows what a Worker gathers.
                [.. shipped.Units.Where(unit => used.Units.Any(other => other.Id == unit.Id) && units.Add(unit.Id))],
                ownBuildings,
                // From the whole catalogue: those for a Deposit are in no match without it. What only other modes have is no Faction's.
                [.. shipped.Recipes.Where(recipe => ownBuildings.Any(building => building.Id == recipe.Factory)
                    && (recipe.Modes.Count == 0 || recipe.Modes.Contains(shipped.Modes[0].Id)) && recipes.Add(recipe.Id))]));
        }

        var files = factions.ToDictionary(faction => $"{faction.Faction.Id}.json", ShippedJson.Write);
        files.Add(RulesFile, ShippedJson.Write(new ShippedRules(
            [.. shipped.Factions.Select(faction => faction.Id)],
            [.. shipped.Goods.Where(good => !goods.Contains(good.Id))],
            [.. shipped.Units.Where(unit => !units.Contains(unit.Id))],
            [.. shipped.Buildings.Where(building => !buildings.Contains(building.Id))],
            [.. shipped.Recipes.Where(recipe => !recipes.Contains(recipe.Id))],
            [.. shipped.Modes], [.. shipped.Environments], shipped.Rules, shipped.BotTuning, standardMap, mapRules, unlistedFills)));

        (ShippedRules rules, ShippedFaction[] read) = Parse(files);
        RequireSame("Goods", shipped.Goods, read.SelectMany(faction => faction.Goods).Concat(rules.Goods), good => good.Id);
        RequireSame("Units", shipped.Units, read.SelectMany(faction => faction.Units).Concat(rules.Units), unit => unit.Id);
        RequireSame("buildings", shipped.Buildings, read.SelectMany(faction => faction.Buildings).Concat(rules.Buildings), building => building.Id);
        RequireSame("recipes", shipped.Recipes, read.SelectMany(faction => faction.Recipes).Concat(rules.Recipes), recipe => recipe.Id);
        RequireSame("Factions", shipped.Factions, read.Select(faction => faction.Faction), faction => faction.Id);
        RequireSame("Match modes", shipped.Modes, rules.Modes, mode => mode.Id);
        RequireSame("Environments", shipped.Environments, rules.Environments, environment => environment.Id);
        if (rules.Rules != shipped.Rules || rules.BotTuning != shipped.BotTuning || rules.StandardMap != standardMap || ShippedJson.Write(rules) != files[RulesFile])
        {
            throw new InvalidOperationException($"{RulesFile} doesn't read back as what the game ships: look at {nameof(ShippedJson)}.");
        }

        return files;
    }

    private static (ShippedRules Rules, ShippedFaction[] Factions) Parse(Dictionary<string, string> files)
    {
        ShippedRules rules = ShippedJson.Read<ShippedRules>(files[RulesFile]);
        return (rules, [.. rules.Factions.Select(id => ShippedJson.Read<ShippedFaction>(files[$"{id}.json"]))]);
    }

    private static void RequireSame<T>(string kind, IReadOnlyList<T> shipped, IEnumerable<T> read, Func<T, DefinitionId> idOf)
        where T : notnull
    {
        T[] all = [.. read];
        DefinitionId[] left = [.. shipped.Select(idOf).Except(all.Select(idOf))];
        if (left.Length > 0)
        {
            throw new InvalidOperationException($"No Faction can use these {kind}: {string.Join(", ", left)}. Put them in a Faction, or take them out of the catalogue.");
        }

        if (!shipped.Select(idOf).SequenceEqual(all.Select(idOf)))
        {
            throw new InvalidOperationException($"The catalogue must list a Faction's {kind} together, after those of the Factions before it. It needs the order {string.Join(", ", all.Select(idOf))}.");
        }

        if (!shipped.SequenceEqual(all))
        {
            DefinitionId wrong = idOf(shipped.Zip(all).First(pair => !pair.First.Equals(pair.Second)).First);
            throw new InvalidOperationException($"\"{wrong}\" doesn't read back as what the game ships: look at {nameof(ShippedJson)}.");
        }
    }
}
