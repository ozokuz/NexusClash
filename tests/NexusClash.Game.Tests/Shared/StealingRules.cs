using System;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;

namespace NexusClash.Tests.Shared;

/// <summary>A Magpie the Robot Factory also makes, in the default match rules for as long as the returned token lives: it steals up to 8 in 3 s and looks like a Pilferer.</summary>
internal static class StealingRules
{
    public static readonly DefinitionId Magpie = new("test_magpie");

    public static IDisposable Install()
    {
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        var restore = new Restore(rules, rules.BuildingCatalog, rules.UnitCatalog);
        UnitDefinition magpie = TestCatalogs.CopyUnit(UnitIds.Worker, unit =>
        {
            unit.Id = Magpie.Value;
            unit.DisplayName = "Magpie";
            unit.GatherGoods = [];
            unit.CanBuild = false;
            unit.StealAmount = 8;
            unit.StealSeconds = 3f;
            unit.ThievesPerBuilding = 3;
            unit.Scene = ResourceCache.Load<PackedScene>("res://Game/Entities/Units/Pilferer/pilferer.tscn");
        });
        rules.UnitCatalog = new UnitCatalogResource { Units = [.. UnitCatalog.Default.All, magpie] };
        rules.BuildingCatalog = new BuildingCatalogResource
        {
            Buildings =
            [
                .. TestCatalogs.RulesWithChanged(
                    TestCatalogs.CopyBuilding(BuildingIds.RobotFactory, factory => factory.Produces = [.. factory.Produces, Magpie.Value])).BuildingCatalog!.Buildings,
            ],
        };
        return restore;
    }

    private sealed class Restore(MatchRulesResource rules, BuildingCatalogResource? buildings, UnitCatalogResource? units) : IDisposable
    {
        public void Dispose()
        {
            rules.BuildingCatalog = buildings;
            rules.UnitCatalog = units;
        }
    }
}
