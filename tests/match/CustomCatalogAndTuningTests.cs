using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Systems.Construction;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.World;
using NexusClash.World.MapGeneration;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// Seam tests verifying that custom MatchRulesResource catalogs, Deposit definitions,
/// building footprints, station range ownership, and externalized construction/placement
/// tuning flow through real Solo and LAN spawn paths.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class CustomCatalogAndTuningTests
{
    private readonly List<Node> cleanupNodes = new();

    [AfterTest]
    public void TearDown()
    {
        for (int i = cleanupNodes.Count - 1; i >= 0; i--)
        {
            Node node = cleanupNodes[i];
            if (GodotObject.IsInstanceValid(node))
            {
                node.GetParent()?.RemoveChild(node);
                node.Free();
            }
        }

        cleanupNodes.Clear();
    }

    private Node3D CreateRoot(string name)
    {
        Node3D root = new() { Name = name };
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(root);
        cleanupNodes.Add(root);
        return root;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CustomCatalogsDriveSoloAndProxySpawnDefinitionsFootprintsAndDepositYield()
    {
        MatchRulesResource defaultRules = MatchConfig.LoadDefaultRules();
        BuildingDefinition defaultTurret = BuildingCatalog.GetBuildingDefinition(BuildingType.Turret)!;
        RobotDefinition defaultWorker = BuildingCatalog.GetRobotDefinition(RobotType.Worker)!;
        GoodDefinition defaultWood = GoodCatalog.GetDefinition(GoodType.Wood)!;

        BuildingDefinition customTurret = (BuildingDefinition)defaultTurret.Duplicate();
        customTurret.DisplayName = "Heavy Custom Turret";
        customTurret.MaxHp = 345;
        customTurret.FootprintSize = new Vector2(5f, 4f);

        RobotDefinition customWorker = (RobotDefinition)defaultWorker.Duplicate();
        customWorker.DisplayName = "Custom Worker";
        customWorker.MaxHp = 111;

        GoodDefinition customWood = (GoodDefinition)defaultWood.Duplicate();
        customWood.DepositYield = 333;

        MatchRulesResource customRules = (MatchRulesResource)defaultRules.Duplicate();
        customRules.BuildingCatalog = new BuildingCatalogResource { Buildings = [customTurret] };
        customRules.RobotCatalog = new RobotCatalogResource { Robots = [customWorker] };
        customRules.GoodCatalog = new GoodCatalogResource { Goods = [customWood] };
        customRules.StartingWorkers = 1;

        MatchConfig config = MatchConfig.FromRules(customRules);
        config.MapSettings = MatchSettings.Default.Map with
        {
            WoodClusters = 2,
            OreClusters = 2,
            CrystalClusters = 0,
            StarterClustersPerSide = 1
        };
        Node3D root = CreateRoot("CustomCatalogMatchRoot");
        ArenaBuildResult arena = ArenaBuilder.BuildArena(root, config, initializeMatch: true);
        MatchController match = arena.MatchController;

        // 1. Opening Worker uses custom RobotDefinition
        IReadOnlyList<Robot> workers = match.GetRobots(SideId.Cyan);
        AssertThat(workers.Count).IsEqual(1);
        AssertThat(workers[0].Definition).IsSame(customWorker);
        AssertThat(workers[0].MaxHp).IsEqual(111);
        AssertThat(workers[0].DisplayName).IsEqual("Custom Worker");

        // 2. Spawned Wood Deposit receives custom GoodDefinition and yield
        Deposit? woodDeposit = null;
        for (int i = 0; i < match.Deposits.Count; i++)
        {
            if (match.Deposits[i].ResourceType == RawResourceType.Wood)
            {
                woodDeposit = match.Deposits[i];
                break;
            }
        }
        AssertThat(woodDeposit).IsNotNull();
        AssertThat(woodDeposit!.Definition).IsSame(customWood);
        AssertThat(woodDeposit.MaxYield).IsEqual(333);
        AssertThat(woodDeposit.RemainingYield).IsEqual(333);

        // 3. Building spawned via ArenaBuilder uses custom BuildingDefinition and updates collider + nav carver
        Building turret = ArenaBuilder.CreateBuildingNode(
            "CustomTurret",
            new Vector3(-24f, 0f, -24f),
            SideId.Cyan,
            BuildingType.Turret,
            config,
            arena.BuildingsRoot,
            startUnderConstruction: false);

        AssertThat(turret.Definition).IsSame(customTurret);
        AssertThat(turret.DisplayName).IsEqual("Heavy Custom Turret");
        AssertThat(turret.MaxHp).IsEqual(345);
        AssertThat(turret.FootprintSize).IsEqual(new Vector2(5f, 4f));

        CollisionShape3D? hitShape = turret.HitBody?.GetChildCount() > 0
            ? turret.HitBody.GetChild(0) as CollisionShape3D
            : null;
        AssertThat(hitShape?.Shape is BoxShape3D).IsTrue();
        BoxShape3D box = (BoxShape3D)hitShape!.Shape!;
        AssertThat(box.Size.X).IsEqualApprox(5f, 0.001f);
        AssertThat(box.Size.Z).IsEqualApprox(4f, 0.001f);

        Vector3[] navVerts = turret.NavObstacle!.Vertices;
        AssertThat(navVerts.Length).IsEqual(4);
        AssertThat(navVerts[0]).IsEqual(new Vector3(-2.5f, 0f, -2f));
        AssertThat(navVerts[2]).IsEqual(new Vector3(2.5f, 0f, 2f));

        // 4. LAN proxy paths also use custom MatchConfig definitions
        Robot proxyRobot = match.SpawnReplicatedRobotProxy(901, SideId.Orange, RobotType.Worker, new Vector3(20f, 0f, 20f), 0f);
        AssertThat(proxyRobot.Definition).IsSame(customWorker);

        match.ApplyReplicatedBuildingProxy(new LanBuildingState
        {
            NetId = 902,
            Side = SideId.Orange,
            Type = BuildingType.Turret,
            Position = new Vector3(18f, 0f, 18f),
            CurrentHp = 345,
            MaxHp = 345,
            IsUnderConstruction = false,
            ConstructionProgress = 1f
        });
        AssertThat(match.TryGetBuildingByNetId(902, out Building? proxyTurret)).IsTrue();
        AssertThat(proxyTurret!.Definition).IsSame(customTurret);
        AssertThat(proxyTurret.FootprintSize).IsEqual(new Vector2(5f, 4f));

        match.ApplyReplicatedDepositProxy(new LanDepositState
        {
            NetId = 903,
            ResourceType = RawResourceType.Wood,
            Position = new Vector3(10f, 0f, 10f),
            MaxYield = 333,
            RemainingYield = 200,
            Footprint = new Vector2(1.4f, 1.4f)
        });
        AssertThat(match.TryGetDepositByNetId(903, out Deposit? proxyDeposit)).IsTrue();
        AssertThat(proxyDeposit!.Definition).IsSame(customWood);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MatchRulesOwnsResourceStationDepositRangeWithoutWoodStationOverwrite()
    {
        MatchRulesResource customRules = (MatchRulesResource)MatchConfig.LoadDefaultRules().Duplicate();
        customRules.ResourceStationDepositRange = 17.5f;

        MatchConfig config = MatchConfig.FromRules(customRules);
        AssertThat(config.ResourceStationDepositRange).IsEqualApprox(17.5f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ConstructionSpeedCapAndPlacementClearancePadsFlowFromMatchRules()
    {
        MatchRulesResource customRules = (MatchRulesResource)MatchConfig.LoadDefaultRules().Duplicate();
        AssertThat(customRules.ConstructionMaxSpeedMultiplier).IsEqualApprox(2f, 0.001f);
        AssertThat(customRules.ConstructionAdditionalBuilderDecay).IsEqualApprox(0.5f, 0.001f);
        AssertThat(customRules.PlacementBoundsMargin).IsEqualApprox(0.5f, 0.001f);
        AssertThat(customRules.PlacementRobotClearancePadding).IsEqualApprox(0.12f, 0.001f);
        AssertThat(customRules.PlacementBuildingClearancePadding).IsEqualApprox(0.2f, 0.001f);
        AssertThat(customRules.PlacementDepositClearancePadding).IsEqualApprox(0.2f, 0.001f);
        AssertThat(customRules.PlacementObstacleClearancePadding).IsEqualApprox(0.1f, 0.001f);

        customRules.ConstructionMaxSpeedMultiplier = 3f;
        customRules.ConstructionAdditionalBuilderDecay = 0.5f;
        MatchConfig config = MatchConfig.FromRules(customRules);

        // 1 builder -> 1.0x; 2 builders -> 3 - (3 - 1) * 0.5 = 2.0x; 3 builders -> 3 - 2 * 0.25 = 2.5x
        AssertThat(Building.CalculateConstructionSpeedMultiplier(1, config)).IsEqualApprox(1f, 0.001f);
        AssertThat(Building.CalculateConstructionSpeedMultiplier(2, config)).IsEqualApprox(2f, 0.001f);
        AssertThat(Building.CalculateConstructionSpeedMultiplier(3, config)).IsEqualApprox(2.5f, 0.001f);
    }
}
