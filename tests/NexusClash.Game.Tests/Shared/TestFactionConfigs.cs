using System;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Tests.Shared;

/// <summary>Changes to the Factions of a <see cref="MatchConfig"/>, and a test-only second Faction made of shipped content.</summary>
internal static class TestFactionConfigs
{
    /// <summary>
    /// A second Faction, the Settlers: the Clankers' HQ, Wood and Ore Stations, Metal Factory and Robot
    /// Factory only, opening with one Combat robot and 15 Wood under a Robot cap of 3.
    /// </summary>
    public static FactionRecord Settlers { get; } = new()
    {
        Id = new DefinitionId("test_settlers"),
        Hq = new DefinitionId("hq"),
        Buildings = [new DefinitionId("wood_station"), new DefinitionId("ore_station"), new DefinitionId("metal_factory"), new DefinitionId("robot_factory")],
        OpeningRobots = [new OpeningRobots(new DefinitionId("combat_robot"), 1)],
        OpeningGoods = ShippedGoods.Of(wood: 15),
        RobotCap = 3,
    };

    extension(MatchConfig config)
    {
        /// <summary>The Faction a Side plays when none is named: the Clankers.</summary>
        public FactionRecord DefaultFaction => config.Factions[0];

        public MatchConfig WithDefaultFaction(Func<FactionRecord, FactionRecord> change)
        {
            config.Factions = [change(config.Factions[0]), .. System.Linq.Enumerable.Skip(config.Factions, 1)];
            return config;
        }

        public MatchConfig WithOpeningWorkers(int count) =>
            config.WithDefaultFaction(faction => faction with { OpeningRobots = [new OpeningRobots(new DefinitionId("worker"), count)] });

        /// <summary>Adds <see cref="Settlers"/> and has Cyan play the Clankers and Orange the Settlers.</summary>
        public MatchConfig WithSettlersForOrange()
        {
            config.Factions = [.. config.Factions, Settlers];
            config.SideFactions = [config.Factions[0].Id, Settlers.Id];
            return config;
        }
    }
}
