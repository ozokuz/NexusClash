using System;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Buildings;

/// <summary>Verifies editor-authored building scenes, Construction site progress, side materials, and preview rendering.</summary>
[TestSuite]
public sealed class BuildingSceneTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void EveryBuildingDefinitionPointsToAuthoredSceneWithRequiredStructureAndComponents()
    {
        Node3D root = new() { Name = "BuildingSceneStructureTestRoot" };
        try
        {
            foreach (BuildingType type in Enum.GetValues<BuildingType>())
            {
                BuildingDefinition? def = BuildingCatalog.GetBuildingDefinition(type);
                AssertThat(def).IsNotNull();
                AssertThat(def!.Scene).IsNotNull();

                Building instance = def.Scene!.Instantiate<Building>();
                AssertThat(instance).IsNotNull();
                root.AddChild(instance);

                AssertThat(instance.Type).IsEqual(type);
                AssertThat(instance.FootprintSize).IsEqual(def.FootprintSize);
                AssertThat(instance.HitBody).IsNotNull();
                AssertThat(instance.NavObstacle).IsNotNull();
                AssertThat(instance.NavObstacle!.IsInGroup(ArenaBuilder.NavSourceGroup)).IsTrue();
                AssertThat(instance.NavObstacle.BlocksNavigation).IsTrue();
                AssertThat(instance.NavObstacle.Size).IsEqual(def.FootprintSize);
                AssertThat(instance.OperationalVisuals).IsNotNull();
                AssertThat(instance.OperationalVisuals!.GetChildCount()).IsGreater(0);
                AssertThat(instance.ConstructionVisuals).IsNotNull();
                AssertThat(instance.ConstructionVisuals!.Visible).IsFalse();
                AssertThat(instance.ConstructionVisuals.GetNodeOrNull<Node3D>("Core")).IsNotNull();
                AssertThat(instance.GetNodeOrNull<Node3D>("SelectionOutline")).IsNotNull();
                AssertThat(instance.GetNodeOrNull<Node3D>("SelectionOutline")!.Visible).IsFalse();
                AssertThat(instance.GetNodeOrNull<Node3D>("SelectionOutline")!.GetChildCount()).IsEqual(4);
                AssertThat(instance.GetNodeOrNull<Node3D>("HealthBarAnchor")).IsNotNull();

                if (BuildingCatalog.IsAutomaticFactory(type))
                {
                    AssertThat(instance.AutomaticFactory).IsNotNull();
                }
                else
                {
                    AssertThat(instance.AutomaticFactory).IsNull();
                }

                if (BuildingCatalog.IsRobotFactory(type))
                {
                    AssertThat(instance.RobotFactory).IsNotNull();
                }
                else
                {
                    AssertThat(instance.RobotFactory).IsNull();
                }

                if (type == BuildingType.Turret)
                {
                    AssertThat(instance.Turret).IsNotNull();
                }
                else
                {
                    AssertThat(instance.Turret).IsNull();
                }
            }
        }
        finally
        {
            root.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ConstructionSiteProgressMatchesExpectedCoreHeightAndPosition()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "ConstructionSiteProgressScene" });
        Node3D root = new() { Name = "ConstructionSiteProgressRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = ArenaBuilder.BuildArena(root);
            Building site = ArenaBuilder.CreateBuildingNode(
                "TestMetalFactorySite",
                new Vector3(-20f, 0f, -20f),
                SideId.Orange,
                BuildingType.MetalFactory,
                arena.Config,
                arena.BuildingsRoot,
                startUnderConstruction: true);

            AssertThat(site.IsUnderConstruction).IsTrue();
            AssertThat(site.OperationalVisuals!.Visible).IsFalse();
            AssertThat(site.ConstructionVisuals!.Visible).IsTrue();

            Node3D? core = site.ConstructionVisuals.GetNodeOrNull<Node3D>("Core");
            AssertThat(core).IsNotNull();
            AssertThat(core!.Scale.Y).IsEqualApprox(0.3f, 0.001f);
            AssertThat(core.Position.Y).IsEqualApprox(0.39f, 0.001f);

            site.StageConstruction(0.5f);
            AssertThat(core.Scale.Y).IsEqualApprox(0.825f, 0.001f);
            AssertThat(core.Position.Y).IsEqualApprox(0.6525f, 0.001f);

            MatchStaging.FinishConstruction(site);
            AssertThat(site.IsOperational).IsTrue();
            AssertThat(site.OperationalVisuals.Visible).IsTrue();
            AssertThat(site.ConstructionVisuals.Visible).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BuildPreviewBridgeRendersOperationalSceneForEveryBuildableType()
    {
        Node3D stage = new() { Name = "PreviewStage" };
        BuildPreviewBridge bridge = new() { Name = "PreviewBridge" };
        try
        {
            Godot.Collections.Array<string> names = bridge.GetBuildableNames();
            AssertThat(names.Count).IsEqual(8);

            foreach (string typeName in names)
            {
                Node3D? visual = bridge.BuildOperationalVisual(stage, typeName);
                AssertThat(visual).IsNotNull();
                var building = visual as Building;
                AssertThat(building).IsNotNull();
                AssertThat(building!.OperationalVisuals!.Visible).IsTrue();
                AssertThat(building.ConstructionVisuals!.Visible).IsFalse();
                AssertThat(building.GetNodeOrNull<Node3D>("SelectionOutline")!.Visible).IsFalse();
            }
        }
        finally
        {
            bridge.Free();
            stage.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SideMaterialsAndHealthBarAnchorHeightMatchCyanAndOrange()
    {
        Node3D root = new() { Name = "BuildingSideMaterialTestRoot" };
        MatchConfig config = MatchConfig.LoadDefault();
        try
        {
            Building playerHq = ArenaBuilder.CreateBuildingNode("PHQ", Vector3.Zero, SideId.Cyan, BuildingType.HQ, config, root);
            Building orangeHq = ArenaBuilder.CreateBuildingNode("AHQ", new Vector3(10f, 0f, 0f), SideId.Orange, BuildingType.HQ, config, root);
            Building turret = ArenaBuilder.CreateBuildingNode("PTurret", new Vector3(20f, 0f, 0f), SideId.Cyan, BuildingType.Turret, config, root);
            Building metalFactory = ArenaBuilder.CreateBuildingNode("AMetal", new Vector3(30f, 0f, 0f), SideId.Orange, BuildingType.MetalFactory, config, root, startUnderConstruction: true);

            MeshInstance3D? playerBody = playerHq.OperationalVisuals!.GetNodeOrNull<MeshInstance3D>("Body");
            MeshInstance3D? orangeBody = orangeHq.OperationalVisuals!.GetNodeOrNull<MeshInstance3D>("Body");
            MeshInstance3D? orangeCore = metalFactory.ConstructionVisuals!.GetNodeOrNull<MeshInstance3D>("Core");

            AssertThat(playerBody).IsNotNull();
            AssertThat(orangeBody).IsNotNull();
            AssertThat(orangeCore).IsNotNull();
            AssertThat(playerBody!.MaterialOverride).IsNotSame(orangeBody!.MaterialOverride);
            AssertThat(orangeCore!.MaterialOverride).IsSame(orangeBody.MaterialOverride);

            AssertThat(playerHq.HealthBarHeight).IsEqualApprox(3.7f, 0.001f);
            AssertThat(turret.HealthBarHeight).IsEqualApprox(2.6f, 0.001f);
            AssertThat(metalFactory.HealthBarHeight).IsEqualApprox(3.0f, 0.001f);
        }
        finally
        {
            root.Free();
        }
    }
}
