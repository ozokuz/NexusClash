using System;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.World.Environments;
using NexusClash.World.MapGeneration;

namespace NexusClash.Tests.Shared;

/// <summary>
/// A second Environment beside the Forest World until disposed, authored as data alone: Ore and Crystal form Starter
/// Clusters, Wood is scarce and looks like Ore, the ground rises one level at most, and it is red with green Obstacles.
/// </summary>
internal sealed class TestWorld : IDisposable
{
    public static readonly DefinitionId Id = new("test_world");

    private readonly EnvironmentCatalogResource _catalog = MatchConfig.LoadDefaultRules().EnvironmentCatalog!;

    public TestWorld()
    {
        Definition = new EnvironmentDefinition
        {
            Id = Id.Value,
            DisplayName = "Test World",
            Description = "Red ground.",
            RawResources = [Raw(ShippedGoods.Ore, 10), Raw(ShippedGoods.Crystal, 8), Raw(ShippedGoods.Wood, 3, forms: false)],
            MaxElevationLevels = 1,
            Look = new EnvironmentLook
            {
                Atmosphere = new Godot.Environment { FogEnabled = true, FogLightColor = Colors.Red },
                SunColor = Colors.Red,
                Ground = new StandardMaterial3D { AlbedoColor = Colors.Red },
                Obstacles = new StandardMaterial3D { AlbedoColor = Colors.Green },
            },
        };
        Definition.RawResources[2].DepositScene = GoodCatalog.GetDepositDefinition(ShippedGoods.Ore)!.Value.Scene;
        _catalog.Environments = [.. _catalog.Environments, Definition];
    }

    public EnvironmentDefinition Definition { get; }

    /// <summary>Its place in the catalogue, and so in Match setup's list.</summary>
    public int Index => _catalog.Environments.Length - 1;

    public void Dispose() => _catalog.Environments = [.. _catalog.Environments.Where(environment => environment != Definition)];

    private static RawResourceDefinition Raw(DefinitionId good, int clusters, bool forms = true) => new()
    {
        Good = good.Value,
        DepositsPerClusterMin = 1,
        DepositsPerClusterMax = 2,
        ClusterRadius = 5f,
        FormsStarterClusters = forms,
        DefaultClusters = clusters,
        MaxClusters = 12,
    };
}
