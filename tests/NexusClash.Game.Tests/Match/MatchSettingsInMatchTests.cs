using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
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
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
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
        SceneRoutes.SceneChanger = s => loaded = s;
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
        using OpenCountry country = new();
        MapSettings map = MatchSettings.Default.Map with
        {
            Clusters = TestMapSettings.Clusters(wood: 6, ore: 6, crystal: 4),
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

        GoodAmounts plentiful = ShippedGoods.Of(wood: 80, ore: 40, crystal: 16, metal: 0, ammo: 48);
        AssertThat(match.GoodsOf(SideId.Cyan)).IsEqual(plentiful);
        AssertThat(match.GoodsOf(SideId.Orange)).IsEqual(plentiful);
        AssertThat(TestUnits.Of(match, SideId.Cyan).Count).IsEqual(4);
        AssertThat(TestUnits.Of(match, SideId.Orange).Count).IsEqual(4);

        MatchConfig config = match.Config!;
        AssertThat(config.MapSettings).IsEqual(map);

        IReadOnlyList<Deposit> deposits = match.Deposits;
        AssertThat(deposits.Count).IsGreater(0);
        foreach (Deposit deposit in deposits)
        {
            int expected = deposit.Good == ShippedGoods.Crystal ? 45 : 120;
            AssertThat(deposit.MaxYield).IsEqual(expected);
        }
    }

    [TestCase]
    public void DenseClusterSettingsNeverFailMapGenerationAndPlaceMore()
    {
        using OpenCountry country = new();
        NavSceneRoot sparse = LoadMatch(new MatchSettings(
            StartingResourcesLevel.Standard,
            DepositYieldLevel.Standard)
        {
            Map = MatchSettings.Default.Map with
            {
                Clusters = TestMapSettings.Clusters(wood: 6, ore: 6, crystal: 4),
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
                Clusters = TestMapSettings.Clusters(wood: 18, ore: 18, crystal: 8),
                StarterClustersPerSide = 3
            }
        });
        IReadOnlyList<Deposit> deposits = dense.MatchController.Deposits;

        AssertThat(dense.MatchController.IsInitialized).IsTrue();

        // The generated Map holds every Cluster requested.
        GeneratedMap map = dense.MatchController.Map!;
        AssertThat(CountClusters(map, ClusterRole.Starter, SideId.Cyan, ShippedGoods.Wood)).IsEqual(3);
        AssertThat(CountClusters(map, ClusterRole.Starter, SideId.Cyan, ShippedGoods.Ore)).IsEqual(3);
        AssertThat(CountClusters(map, ClusterRole.Starter, SideId.Orange, ShippedGoods.Wood)).IsEqual(3);
        AssertThat(CountClusters(map, ClusterRole.Starter, SideId.Orange, ShippedGoods.Ore)).IsEqual(3);
        AssertThat(CountClusters(map, ClusterRole.Contested, null, ShippedGoods.Wood)).IsEqual(12);
        AssertThat(CountClusters(map, ClusterRole.Contested, null, ShippedGoods.Ore)).IsEqual(12);
        AssertThat(CountClusters(map, ClusterRole.Contested, null, ShippedGoods.Crystal)).IsEqual(8);
        AssertThat(CountWoodAndOre(deposits)).IsGreater(sparseWoodAndOre);
    }

    private static int CountClusters(GeneratedMap map, ClusterRole role, SideId? side, DefinitionId type)
    {
        int count = 0;
        foreach (GeneratedCluster cluster in map.Clusters)
        {
            if (cluster.Role == role && cluster.Side == side && cluster.Good == type)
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
            if (deposit.Good != ShippedGoods.Crystal)
            {
                count++;
            }
        }
        return count;
    }
}
