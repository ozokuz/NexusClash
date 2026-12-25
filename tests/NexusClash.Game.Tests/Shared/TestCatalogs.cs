using System;
using System.Linq;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;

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

    /// <summary>The default rules with a catalogue of every shipped building, followed by <paramref name="added"/>, which the default Faction may place too.</summary>
    public static MatchRulesResource RulesWithAdded(params BuildingDefinition[] added)
    {
        MatchRulesResource rules = RulesWith([.. BuildingCatalog.Default.All, .. added]);
        var faction = (FactionDefinition)rules.FactionCatalog!.Factions[0].Duplicate();
        faction.Buildings = [.. faction.Buildings, .. added.Select(b => b.Id)];
        rules.FactionCatalog = new FactionCatalogResource { Factions = [faction, .. rules.FactionCatalog.Factions.Skip(1)] };
        return rules;
    }

    /// <summary>The default rules with <paramref name="changed"/> in place of the shipped buildings of the same ids.</summary>
    public static MatchRulesResource RulesWithChanged(params BuildingDefinition[] changed) =>
        RulesWith([.. BuildingCatalog.Default.All.Select(b => changed.FirstOrDefault(c => c.Id == b.Id) ?? b)]);

    /// <summary>A copy of the shipped Unit <paramref name="id"/>, changed by <paramref name="edit"/>.</summary>
    public static UnitDefinition CopyUnit(DefinitionId id, Action<UnitDefinition> edit)
    {
        var copy = (UnitDefinition)UnitCatalog.Default.Find(id)!.Duplicate();
        edit(copy);
        return copy;
    }

    /// <summary>The default rules with a catalogue of every shipped Unit, followed by <paramref name="added"/>, which the Robot Factory makes too.</summary>
    public static MatchRulesResource RulesWithAdded(params UnitDefinition[] added)
    {
        MatchRulesResource rules = RulesWithChanged(
            CopyBuilding(BuildingIds.RobotFactory, factory => factory.Produces = [.. factory.Produces, .. added.Select(r => r.Id)]));
        rules.UnitCatalog = new UnitCatalogResource { Units = [.. UnitCatalog.Default.All, .. added] };
        return rules;
    }

    /// <summary>The default rules with <paramref name="buildings"/> and <paramref name="units"/> in place of the shipped ones of the same ids.</summary>
    public static MatchRulesResource RulesWithChanged(BuildingDefinition[] buildings, UnitDefinition[] units)
    {
        MatchRulesResource rules = RulesWithChanged(buildings);
        rules.UnitCatalog = new UnitCatalogResource
        {
            Units = [.. UnitCatalog.Default.All.Select(r => units.FirstOrDefault(c => c.Id == r.Id) ?? r)],
        };
        return rules;
    }

    private static MatchRulesResource RulesWith(BuildingDefinition[] buildings)
    {
        var rules = (MatchRulesResource)MatchConfig.LoadDefaultRules().Duplicate();
        rules.BuildingCatalog = new BuildingCatalogResource { Buildings = buildings };
        return rules;
    }
}
