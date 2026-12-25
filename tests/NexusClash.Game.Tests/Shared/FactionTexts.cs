using System.Collections.Generic;
using System.Linq;
using NexusClash.Data;
using NexusClash.Factions;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Tests.Shared;

/// <summary>Checks the texts each Faction authors, for the Faction picker and the Field Guide.</summary>
internal static class FactionTexts
{
    /// <summary>What is wrong with the texts of <paramref name="faction"/>; empty when they are complete.</summary>
    public static IReadOnlyList<string> Problems(FactionDefinition faction, BuildingCatalog buildings, UnitCatalog units)
    {
        List<string> problems = [];
        if (string.IsNullOrWhiteSpace(faction.DisplayName))
        {
            problems.Add($"{faction.Id} has no name.");
        }

        if (string.IsNullOrWhiteSpace(faction.People))
        {
            problems.Add($"{faction.Id} doesn't say who its people are.");
        }

        // One sentence: it ends with the only full stop.
        if (string.IsNullOrWhiteSpace(faction.Rule) || faction.Rule.TrimEnd().IndexOf('.') != faction.Rule.TrimEnd().Length - 1)
        {
            problems.Add($"{faction.Id} doesn't give its Rule in one sentence.");
        }

        if (faction.GuidePage is not { Picture: not null } page || string.IsNullOrWhiteSpace(page.Title) || string.IsNullOrWhiteSpace(page.Body))
        {
            problems.Add($"{faction.Id} has no whole page in the Field Guide.");
        }

        string[] roster = [.. faction.Buildings.Select(id => buildings.Find(new DefinitionId(id))?.Hero ?? string.Empty)
            .Where(hero => hero.Length > 0).Select(hero => units.GetDisplayName(new DefinitionId(hero)))];
        if (faction.Heroes.Length != ShippedGaps.HeroesOf(new DefinitionId(faction.Id)) || !faction.Heroes.SequenceEqual(roster))
        {
            problems.Add($"{faction.Id} names the Heroes [{string.Join(", ", faction.Heroes)}], but its buildings house [{string.Join(", ", roster)}].");
        }

        return problems;
    }
}
