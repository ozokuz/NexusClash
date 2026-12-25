using System;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Factions;
using NexusClash.Factions.Rules;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;

namespace NexusClash.Tests.Shared;

/// <summary>
/// A test-only Faction with a Hoard, the Hoarders, in the default match rules for as long as the returned token lives.
/// They are the Clankers in the kobolds' HQ, which has something to pile up at every level.
/// </summary>
internal static class HoardRules
{
    public static readonly DefinitionId Hoarders = new("test_hoarders");
    public static readonly DefinitionId Lair = new("test_lair");

    public static IDisposable Install()
    {
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        var restore = new Restore(rules, rules.FactionCatalog, rules.BuildingCatalog);
        rules.BuildingCatalog = new BuildingCatalogResource
        {
            Buildings =
            [
                .. BuildingCatalog.Default.All,
                TestCatalogs.CopyBuilding(BuildingIds.Hq, lair =>
                {
                    lair.Id = Lair.Value;
                    lair.DisplayName = "Lair";
                    lair.Scene = GD.Load<PackedScene>("res://Game/Entities/Buildings/KoboldHq/kobold_hq.tscn");
                }),
            ],
        };
        FactionDefinition[] shipped = rules.FactionCatalog!.Factions;
        var hoarders = (FactionDefinition)shipped[0].Duplicate();
        hoarders.Id = Hoarders.Value;
        hoarders.DisplayName = "Hoarders";
        hoarders.Hq = Lair.Value;
        hoarders.Buildings = [.. hoarders.Buildings.Select(id => id == BuildingIds.Hq.Value ? Lair.Value : id)];
        hoarders.Hoard = MakeHoard();
        rules.FactionCatalog = new FactionCatalogResource { Factions = [shipped[0], hoarders] };
        return restore;
    }

    /// <summary>The Hoarders for both Sides.</summary>
    public static MatchSettings Settings() => MatchSettings.Default with { Factions = [Hoarders, Hoarders] };

    public static HoardDefinition MakeHoard() => new()
    {
        WeightPerLevel = 40,
        MaxLevel = 6,
        DamagePerLevel = 0.05f,
        ProtectionPerLevel = 0.04f,
        Statuses =
        [
            new RuleStatusDefinition
            {
                Id = "hoard",
                Title = "Hoard",
                Description = "For each level its Units deal {DamagePerLevel:share} more damage and take {ProtectionPerLevel:share} less.",
            },
        ],
        Measures =
        [
            new RuleMeasureDefinition { Id = "level", Text = "Level {amount} of {goal}" },
            new RuleMeasureDefinition { Id = "stored", Text = "{amount}/{goal} Hoard" },
        ],
    };

    private sealed class Restore(MatchRulesResource rules, FactionCatalogResource? factions, BuildingCatalogResource? buildings) : IDisposable
    {
        public void Dispose()
        {
            rules.FactionCatalog = factions;
            rules.BuildingCatalog = buildings;
        }
    }
}
