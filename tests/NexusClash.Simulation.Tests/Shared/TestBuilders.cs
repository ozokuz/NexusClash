using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// A test-only Faction, the Builders: Elarans who can also place every building that no Faction lists. They play on
/// two test worlds that hold every Raw resource their chains need, which the shipped Environments don't yet.
/// </summary>
internal static class TestBuilders
{
    public static readonly DefinitionId Builders = new("test_builders");
    public static readonly DefinitionId Worker = new("human_worker");

    public static readonly EnvironmentRecord Forest = World("test_forest", "wood", "ore", "crystal", "stone", "clay", "coal", "berries", "herbs", "water");
    public static readonly EnvironmentRecord MineralPlanet = World("test_mineral_planet", "ore", "crystal", "stone", "ice", "salt", "sulphur", "gas", "petrified_wood");

    /// <summary>The shipped catalogue with the Builders and their worlds.</summary>
    public static MatchDefinitions Catalogue()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        FactionRecord elarans = shipped.GetFaction(new DefinitionId("elarans"));
        return shipped.With(
            factions: [elarans with { Id = Builders, Buildings = [.. elarans.Buildings, .. ShippedData.Rules.Buildings.Select(building => building.Id)] }],
            environments: [Forest, MineralPlanet]);
    }

    /// <summary>What a match between Builders in <paramref name="mode"/> on <paramref name="world"/> holds.</summary>
    public static MatchDefinitions For(EnvironmentRecord world, DefinitionId mode) => Catalogue().ReachableBy([Builders], RawResourcesOf(world), mode);

    public static IEnumerable<DefinitionId> RawResourcesOf(EnvironmentRecord world) => world.RawResources.Select(raw => raw.Good);

    private static EnvironmentRecord World(string id, params string[] raw) => new()
    {
        Id = new DefinitionId(id),
        RawResources = [.. raw.Select(good => new RawResourceRules { Good = new DefinitionId(good), Deposits = new DepositCountRange(1, 1), ClusterRadius = 1f })],
        MaxElevationLevels = MapSettings.MaxElevationLevels,
    };
}
