using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using static GdUnit4.Assertions;
using NexusClash.Tests.Shared;

namespace NexusClash.Tests.Match;

/// <summary>
/// The Match settings chosen when a match is loaded shape that match for both sides:
/// Stockpiles, Deposit yields and the Cluster counts of the generated Map.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchSettingsInMatchTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        SceneRoutes.SetLoaderForTesting(null);
        SceneRoutes.ResetMatchSettingsForTesting();
        if (_host != null && GodotObject.IsInstanceValid(_host))
        {
            _host.GetParent()?.RemoveChild(_host);
            _host.Free();
        }
        _host = null;
    }

    private NavSceneRoot LoadMatch(MatchSettings settings)
    {
        string? loaded = null;
        SceneRoutes.SetLoaderForTesting(s => loaded = s);
        SceneRoutes.LoadMatchScene(settings);
        AssertThat(loaded).IsEqual(SceneRoutes.MatchSceneName);

        _host = new Node3D { Name = "MatchSettingsHost" };
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(_host);
        var nav = NavSceneRoot.Instantiate();
        _host.AddChild(nav);
        return nav;
    }

    [TestCase]
    public void LoadedMatchUsesChosenStockpilesYieldsAndClusterCountsForBothSides()
    {
        MapSettings map = MatchSettings.Default.Map with
        {
            WoodClusters = 6,
            OreClusters = 6,
            CrystalClusters = 4,
            StarterClustersPerSide = 1
        };
        MatchSettings chosen = new(
            StartingResourcesLevel.Plentiful,
            DepositYieldLevel.Poor)
        {
            Map = map
        };

        NavSceneRoot nav = LoadMatch(chosen);
        MatchController match = nav.MatchController;

        GoodAmounts plentiful = new(wood: 80, ore: 40, crystal: 16, metal: 0, ammo: 48);
        AssertThat(match.GoodsOf(SideId.Cyan)).IsEqual(plentiful);
        AssertThat(match.GoodsOf(SideId.Orange)).IsEqual(plentiful);
        AssertThat(match.GetRobots(SideId.Cyan).Count).IsEqual(4);
        AssertThat(match.GetRobots(SideId.Orange).Count).IsEqual(4);

        MatchConfig config = match.Config!;
        AssertThat(config.MapSettings).IsEqual(map);

        IReadOnlyList<Deposit> deposits = match.Deposits;
        AssertThat(deposits.Count).IsGreater(0);
        foreach (Deposit deposit in deposits)
        {
            int expected = deposit.ResourceType == RawResourceType.Crystal ? 45 : 120;
            AssertThat(deposit.MaxYield).IsEqual(expected);
        }
    }

    [TestCase]
    public void DenseClusterSettingsNeverFailMapGenerationAndPlaceMore()
    {
        NavSceneRoot sparse = LoadMatch(new MatchSettings(
            StartingResourcesLevel.Standard,
            DepositYieldLevel.Standard)
        {
            Map = MatchSettings.Default.Map with
            {
                WoodClusters = 6,
                OreClusters = 6,
                CrystalClusters = 4,
                StarterClustersPerSide = 1
            }
        });
        int sparseWoodAndOre = CountWoodAndOre(sparse.MatchController.Deposits);
        TearDown();

        NavSceneRoot dense = LoadMatch(new MatchSettings(
            StartingResourcesLevel.Standard,
            DepositYieldLevel.Standard)
        {
            Map = MatchSettings.Default.Map with
            {
                WoodClusters = 18,
                OreClusters = 18,
                CrystalClusters = 8,
                StarterClustersPerSide = 3
            }
        });
        IReadOnlyList<Deposit> deposits = dense.MatchController.Deposits;

        AssertThat(dense.MatchController.IsInitialized).IsTrue();

        // The generated Map holds every Cluster requested.
        GeneratedMap map = dense.MatchController.Map!;
        AssertThat(CountClusters(map, ClusterRole.Starter, SideId.Cyan, RawResourceType.Wood)).IsEqual(3);
        AssertThat(CountClusters(map, ClusterRole.Starter, SideId.Cyan, RawResourceType.Ore)).IsEqual(3);
        AssertThat(CountClusters(map, ClusterRole.Starter, SideId.Orange, RawResourceType.Wood)).IsEqual(3);
        AssertThat(CountClusters(map, ClusterRole.Starter, SideId.Orange, RawResourceType.Ore)).IsEqual(3);
        AssertThat(CountClusters(map, ClusterRole.Contested, null, RawResourceType.Wood)).IsEqual(12);
        AssertThat(CountClusters(map, ClusterRole.Contested, null, RawResourceType.Ore)).IsEqual(12);
        AssertThat(CountClusters(map, ClusterRole.Contested, null, RawResourceType.Crystal)).IsEqual(8);
        AssertThat(CountWoodAndOre(deposits)).IsGreater(sparseWoodAndOre);
    }

    private static int CountClusters(GeneratedMap map, ClusterRole role, SideId? side, RawResourceType type)
    {
        int count = 0;
        foreach (GeneratedCluster cluster in map.Clusters)
        {
            if (cluster.Role == role && cluster.Side == side && cluster.Type == type)
            {
                count++;
            }
        }
        return count;
    }

    private static int CountWoodAndOre(IReadOnlyList<Deposit> deposits)
    {
        int count = 0;
        foreach (Deposit deposit in deposits)
        {
            if (deposit.ResourceType != RawResourceType.Crystal)
            {
                count++;
            }
        }
        return count;
    }
}
