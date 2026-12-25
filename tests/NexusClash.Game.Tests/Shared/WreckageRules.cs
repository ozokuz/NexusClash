using System;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;
using NexusClash.Tools;

namespace NexusClash.Tests.Shared;

/// <summary>
/// Clankers that live off wrecks, in the default match rules for as long as the returned token lives: what is
/// destroyed near them leaves Scrap, Workers bring it to the HQ, the Robot Factory and the Turret can be
/// Cranked, and the Robot Factory also makes Sprockets, which take half a place.
/// </summary>
internal static class WreckageRules
{
    public static readonly DefinitionId Scrap = new("test_scrap");
    public static readonly DefinitionId Sprocket = new("test_sprocket");

    public static IDisposable Install()
    {
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        var restore = new Restore(rules, rules.GoodCatalog, rules.FactionCatalog, rules.BuildingCatalog, rules.UnitCatalog);
        CrankDefinition crank = new() { WorkFactor = 2f, HpShareLostPerSecond = 0.03f, BlastDamage = 40, BlastRadius = 3f };
        UnitDefinition worker = TestCatalogs.CopyUnit(UnitIds.Worker, unit => unit.GatherGoods = [.. unit.GatherGoods, Scrap.Value]);
        UnitDefinition sprocket = TestCatalogs.CopyUnit(UnitIds.CombatRobot, unit =>
        {
            unit.Id = Sprocket.Value;
            unit.DisplayName = "Sprocket";
            unit.HalfPlaces = 1;
        });
        rules.GoodCatalog = new GoodCatalogResource
        {
            Goods =
            [
                .. Array.ConvertAll<DefinitionId, GoodDefinition>([.. MatchGoods.Shipped.All], good => GoodCatalog.GetDefinition(good)!),
                new GoodDefinition { Id = Scrap.Value, DisplayName = "Scrap", Use = "Test Good", BarColor = new Godot.Color(0.62f, 0.45f, 0.3f) },
            ],
        };
        rules.BuildingCatalog = new BuildingCatalogResource
        {
            Buildings =
            [
                .. TestCatalogs.RulesWithChanged(
                    TestCatalogs.CopyBuilding(BuildingIds.Hq, hq => hq.DeliveryGood = Scrap.Value),
                    TestCatalogs.CopyBuilding(BuildingIds.Turret, turret => turret.Crank = crank),
                    TestCatalogs.CopyBuilding(BuildingIds.RobotFactory, factory =>
                    {
                        factory.Crank = crank;
                        factory.Produces = [.. factory.Produces, Sprocket.Value];
                    })).BuildingCatalog!.Buildings,
            ],
        };
        rules.UnitCatalog = new UnitCatalogResource
        {
            Units = [.. Array.ConvertAll<UnitDefinition, UnitDefinition>([.. UnitCatalog.Default.All], unit => unit.DefinitionId == UnitIds.Worker ? worker : unit), sprocket],
        };
        var clankers = (FactionDefinition)rules.FactionCatalog!.Factions[0].Duplicate();
        clankers.Wreckage = new WreckageDefinition { Good = Scrap.Value, Range = 10f, BuildingShare = 0.25f, UnitShare = 0.5f, UnitMinimum = 2, Seconds = 120f };
        rules.FactionCatalog = new FactionCatalogResource { Factions = [clankers] };
        return restore;
    }

    private sealed class Restore(
        MatchRulesResource rules, GoodCatalogResource? goods, FactionCatalogResource? factions, BuildingCatalogResource? buildings, UnitCatalogResource? units) : IDisposable
    {
        public void Dispose()
        {
            rules.GoodCatalog = goods;
            rules.FactionCatalog = factions;
            rules.BuildingCatalog = buildings;
            rules.UnitCatalog = units;
        }
    }
}
