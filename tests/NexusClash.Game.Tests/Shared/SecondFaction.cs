using System;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;

namespace NexusClash.Tests.Shared;

/// <summary>
/// A test-only second Faction, the Homesteaders, added to the default match rules for as long as the
/// returned token lives, so Match setup, LAN and Replays offer and play it as they would a shipped
/// one. Its Workshop makes only the Hauler (a Worker that needs no Crystal), and it uses neither
/// Crystal nor Ammo.
/// </summary>
internal static class SecondFaction
{
    public static readonly DefinitionId Clankers = new("clankers");
    public static readonly DefinitionId Homesteaders = new("test_homesteaders");
    public static readonly DefinitionId Workshop = new("test_workshop");
    public static readonly DefinitionId Hauler = new("test_hauler");

    /// <summary>What the Homesteaders place, in Build bar order.</summary>
    public static readonly DefinitionId[] Buildings = [BuildingIds.OreStation, BuildingIds.WoodStation, BuildingIds.MetalFactory, Workshop];

    public static IDisposable Install()
    {
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        var restore = new Restore(rules, rules.FactionCatalog, rules.BuildingCatalog, rules.RobotCatalog);
        FactionDefinition homesteaders = new()
        {
            Id = Homesteaders.Value,
            DisplayName = "Homesteaders",
            Hq = BuildingIds.Hq.Value,
            Buildings = Array.ConvertAll(Buildings, id => id.Value),
            OpeningRobots = new() { [Hauler.Value] = 3 },
            OpeningGoods = new() { ["wood"] = 60, ["ore"] = 30 },
            RobotCap = 9,
        };
        RobotDefinition hauler = TestCatalogs.CopyRobot(RobotIds.Worker, robot =>
        {
            robot.Id = Hauler.Value;
            robot.DisplayName = "Hauler";
            robot.BuildCost = new() { ["metal"] = 4 };
        });
        BuildingDefinition workshop = TestCatalogs.CopyBuilding(BuildingIds.RobotFactory, building =>
        {
            building.Id = Workshop.Value;
            building.DisplayName = "Workshop";
            building.Produces = [Hauler.Value];
        });
        rules.RobotCatalog = new RobotCatalogResource { Robots = [.. RobotCatalog.Default.All, hauler] };
        rules.BuildingCatalog = new BuildingCatalogResource { Buildings = [.. BuildingCatalog.Default.All, workshop] };
        rules.FactionCatalog = new FactionCatalogResource { Factions = [.. MatchConfig.AvailableFactions, homesteaders] };
        return restore;
    }

    private sealed class Restore(
        MatchRulesResource rules, FactionCatalogResource? factions, BuildingCatalogResource? buildings, RobotCatalogResource? robots) : IDisposable
    {
        public void Dispose()
        {
            rules.FactionCatalog = factions;
            rules.BuildingCatalog = buildings;
            rules.RobotCatalog = robots;
        }
    }
}
