using System;
using System.Linq;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Tests.Shared;

/// <summary>Match rules with their own copy of a shipped catalogue, changed for one test.</summary>
internal static class TestCatalogs
{
    /// <summary>A copy of the shipped building <paramref name="id"/>, changed by <paramref name="edit"/>.</summary>
    public static BuildingDefinition CopyBuilding(DefinitionId id, Action<BuildingDefinition> edit)
    {
        var copy = (BuildingDefinition)BuildingCatalog.Default.Find(id)!.Duplicate();
        edit(copy);
        return copy;
    }

    /// <summary>The default rules with a catalogue of every shipped building, followed by <paramref name="added"/>.</summary>
    public static MatchRulesResource RulesWithAdded(params BuildingDefinition[] added) =>
        RulesWith([.. BuildingCatalog.Default.All, .. added]);

    /// <summary>The default rules with <paramref name="changed"/> in place of the shipped buildings of the same ids.</summary>
    public static MatchRulesResource RulesWithChanged(params BuildingDefinition[] changed) =>
        RulesWith([.. BuildingCatalog.Default.All.Select(b => changed.FirstOrDefault(c => c.Id == b.Id) ?? b)]);

    private static MatchRulesResource RulesWith(BuildingDefinition[] buildings)
    {
        var rules = (MatchRulesResource)MatchConfig.LoadDefaultRules().Duplicate();
        rules.BuildingCatalog = new BuildingCatalogResource { Buildings = buildings };
        return rules;
    }
}
