using System;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;

namespace NexusClash.Tests.Shared;

/// <summary>
/// A test-only Drill yard for the Clankers, in the default match rules for as long as the returned
/// token lives: two at a time, Workers Retrain there into Combat robots or Pikemen, and either back. Beside it a
/// Bloomery that stops without a crew of up to two Workers.
/// </summary>
internal static class RetrainingRules
{
    public static readonly DefinitionId Yard = new("test_drill_yard");
    public static readonly DefinitionId Bloomery = new("test_bloomery");
    public static readonly DefinitionId Pikeman = new("test_pikeman");

    /// <summary>How long every change takes.</summary>
    public const float Seconds = 2f;

    public static IDisposable Install()
    {
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        var restore = new Restore(rules, rules.FactionCatalog, rules.BuildingCatalog, rules.UnitCatalog);
        UnitDefinition pikeman = TestCatalogs.CopyUnit(UnitIds.CombatRobot, unit =>
        {
            unit.Id = Pikeman.Value;
            unit.DisplayName = "Pikeman";
            unit.MagazineCapacity = 0;
            unit.WeaponGood = string.Empty;
        });
        BuildingDefinition yard = TestCatalogs.CopyBuilding(BuildingIds.MetalFactory, building =>
        {
            building.Id = Yard.Value;
            building.DisplayName = "Drill yard";
            building.IsAutomaticFactory = false;
            building.Places = 2;
            building.Retrains =
            [
                new RetrainDefinition { From = "worker", To = "combat_robot", Cost = new() { ["metal"] = 6 }, Seconds = Seconds },
                new RetrainDefinition { From = "worker", To = Pikeman.Value, Cost = new() { ["wood"] = 10 }, Seconds = Seconds },
                new RetrainDefinition { From = "combat_robot", To = "worker", Seconds = Seconds },
                new RetrainDefinition { From = Pikeman.Value, To = "worker", Seconds = Seconds },
            ];
        });
        BuildingDefinition bloomery = TestCatalogs.CopyBuilding(BuildingIds.MetalFactory, building =>
        {
            building.Id = Bloomery.Value;
            building.DisplayName = "Bloomery";
            building.Places = 2;
            building.CrewMembers = [new CrewMemberDefinition { Unit = "worker", Speed = 0.5f }];
        });
        var clankers = (FactionDefinition)rules.FactionCatalog!.Factions[0].Duplicate();
        clankers.Buildings = [.. clankers.Buildings, Yard.Value, Bloomery.Value];
        rules.UnitCatalog = new UnitCatalogResource { Units = [.. UnitCatalog.Default.All, pikeman] };
        rules.BuildingCatalog = new BuildingCatalogResource { Buildings = [.. BuildingCatalog.Default.All, yard, bloomery] };
        rules.FactionCatalog = new FactionCatalogResource { Factions = [clankers] };
        return restore;
    }

    private sealed class Restore(
        MatchRulesResource rules, FactionCatalogResource? factions, BuildingCatalogResource? buildings, UnitCatalogResource? units) : IDisposable
    {
        public void Dispose()
        {
            rules.FactionCatalog = factions;
            rules.BuildingCatalog = buildings;
            rules.UnitCatalog = units;
        }
    }
}
