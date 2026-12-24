using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Robots;

/// <summary>Verifies editor-authored Robot base and derived scenes, Definition spawning, and side materials.</summary>
[TestSuite]
public sealed class RobotSceneTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void RobotDefinitionsPointAtAuthoredInheritedScenes()
    {
        RobotDefinition? workerDef = RobotCatalog.Default.Find(RobotIds.Worker);
        RobotDefinition? combatDef = RobotCatalog.Default.Find(RobotIds.CombatRobot);

        AssertThat(workerDef).IsNotNull();
        AssertThat(workerDef!.Scene).IsNotNull();
        AssertThat(workerDef.Scene!.ResourcePath).IsEqual("res://Game/Entities/Robots/Worker/worker.tscn");

        AssertThat(combatDef).IsNotNull();
        AssertThat(combatDef!.Scene).IsNotNull();
        AssertThat(combatDef.Scene!.ResourcePath).IsEqual("res://Game/Entities/Robots/CombatRobot/combat_robot.tscn");

        PackedScene? baseScene = ResourceLoader.Load<PackedScene>("res://Game/Entities/Robots/robot.tscn");
        AssertThat(baseScene).IsNotNull();
    }

    /// <summary>
    /// The limit of ADR 0016. A Robot meant to be wider is a new decision: this test should fail when
    /// one is added, and get an exception made on purpose.
    /// </summary>
    [TestCase]
    [RequireGodotRuntime]
    public void EveryAuthoredRobotIsAtMostHalfABuildGridCellWide()
    {
        RobotDefinition[] definitions = AuthoredDefinitions();

        AssertThat(definitions.Length).IsGreater(0);
        foreach (RobotDefinition definition in definitions)
        {
            AssertThat(definition.Radius * 2f)
                .OverrideFailureMessage($"{definition.DisplayName} is {definition.Radius * 2f} m wide")
                .IsLessEqual(BuildGrid.CellSize * 0.5f);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EveryRobotIsDrawnAsWideAsItIsInTheSimulation()
    {
        foreach (RobotDefinition definition in AuthoredDefinitions())
        {
            Robot robot = definition.Scene!.Instantiate<Robot>();
            try
            {
                float left = float.MaxValue;
                float right = float.MinValue;
                foreach (MeshInstance3D mesh in robot.GetNode<Node3D>("Visuals").GetChildren().OfType<MeshInstance3D>().Where(mesh => !IsGroundRing(mesh)))
                {
                    Aabb box = mesh.Transform * mesh.GetAabb();
                    left = Mathf.Min(left, box.Position.X);
                    right = Mathf.Max(right, box.End.X);
                }

                AssertThat(right - left)
                    .OverrideFailureMessage($"{definition.DisplayName} is drawn {right - left} m wide, but is {definition.Radius * 2f} m wide")
                    .IsEqualApprox(definition.Radius * 2f, 0.005f);
            }
            finally
            {
                robot.Free();
            }
        }
    }

    /// <summary>
    /// Avoidance keeps a Robot its radius off walls whichever way it faces, so a body with corners further
    /// out would show inside buildings. The Cannon and the Visor stick out of the body on purpose.
    /// </summary>
    [TestCase]
    [RequireGodotRuntime]
    public void EveryRobotsBodyIsDrawnInsideItsRadiusWhicheverWayItFaces()
    {
        foreach (RobotDefinition definition in AuthoredDefinitions())
        {
            Robot robot = definition.Scene!.Instantiate<Robot>();
            try
            {
                foreach (MeshInstance3D mesh in robot.GetNode<Node3D>("Visuals").GetChildren().OfType<MeshInstance3D>()
                    .Where(mesh => !IsGroundRing(mesh) && mesh.Name != "Cannon" && mesh.Name != "Visor"))
                {
                    float reach = mesh.Mesh.GetFaces().Select(vertex => mesh.Transform * vertex).Max(vertex => new Vector2(vertex.X, vertex.Z).Length());
                    AssertThat(reach)
                        .OverrideFailureMessage($"{definition.DisplayName}'s {mesh.Name} reaches {reach} m out, past its radius of {definition.Radius} m")
                        .IsLessEqual(definition.Radius + 0.001f);
                }
            }
            finally
            {
                robot.Free();
            }
        }
    }

    /// <summary>The selection and "will move" rings lie on the ground round a Robot, not on its body.</summary>
    private static bool IsGroundRing(MeshInstance3D mesh) => mesh.Name == "SelectionRing" || mesh.Name == "WillMoveRing";

    [TestCase]
    [RequireGodotRuntime]
    public void SpawnedRobotsReceiveDefinitionWireExportedChildrenAndApplySideMaterials()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "RobotSceneTestHost" });
        Node3D root = new() { Name = "Root" };
        runner.Scene().AddChild(root);

        try
        {
            MatchConfig config = new();

            Robot playerWorker = ArenaBuilder.CreateRobotNode(
                SideId.Cyan, RobotIds.Worker, new Vector3(-2f, 0f, 0f), 0f, config, root);
            Robot orangeWorker = ArenaBuilder.CreateRobotNode(
                SideId.Orange, RobotIds.Worker, new Vector3(2f, 0f, 0f), 0f, config, root);
            Robot playerCombat = ArenaBuilder.CreateRobotNode(
                SideId.Cyan, RobotIds.CombatRobot, new Vector3(-2f, 0f, 3f), 0f, config, root);
            Robot orangeCombat = ArenaBuilder.CreateRobotNode(
                SideId.Orange, RobotIds.CombatRobot, new Vector3(2f, 0f, 3f), 0f, config, root);

            // Definitions received on scene root
            AssertThat(playerWorker.Definition).IsNotNull();
            AssertThat(playerWorker.Definition!.DefinitionId).IsEqual(RobotIds.Worker);
            AssertThat(playerCombat.Definition).IsNotNull();
            AssertThat(playerCombat.Definition!.DefinitionId).IsEqual(RobotIds.CombatRobot);

            // Exported behaviour and movement wiring
            AssertThat(playerWorker.Mover).IsNotNull();
            AssertThat(playerWorker.Mover!.Radius).IsEqualApprox(0.25f, 0.001f);
            AssertThat(playerWorker.Mover.Height).IsEqualApprox(1.4f, 0.001f);
            AssertThat(playerWorker.Worker).IsNotNull();
            AssertThat(playerWorker.Combat).IsNull();
            AssertThat(playerWorker.HealthBarHeight).IsEqualApprox(1.167f, 0.001f);

            AssertThat(playerCombat.Mover).IsNotNull();
            AssertThat(playerCombat.Mover!.Radius).IsEqualApprox(0.25f, 0.001f);
            AssertThat(playerCombat.Mover.Height).IsEqualApprox(1.5f, 0.001f);
            AssertThat(playerCombat.Combat).IsNotNull();
            AssertThat(playerCombat.Worker).IsNull();
            AssertThat(playerCombat.HealthBarHeight).IsEqualApprox(1.06f, 0.001f);

            // Scene visuals and collider
            AssertThat(playerWorker.GetNodeOrNull<StaticBody3D>("HitBody")).IsNotNull();
            AssertThat(playerWorker.GetNodeOrNull<MeshInstance3D>("Visuals/Chassis")).IsNotNull();
            AssertThat(playerWorker.GetNodeOrNull<MeshInstance3D>("Visuals/Visor")).IsNotNull();
            AssertThat(playerWorker.GetNodeOrNull<Node3D>("Visuals/HealthBarAnchor")).IsNotNull();

            AssertThat(playerCombat.GetNodeOrNull<StaticBody3D>("HitBody")).IsNotNull();
            AssertThat(playerCombat.GetNodeOrNull<MeshInstance3D>("Visuals/Chassis")).IsNotNull();
            AssertThat(playerCombat.GetNodeOrNull<MeshInstance3D>("Visuals/TurretHead")).IsNotNull();
            AssertThat(playerCombat.GetNodeOrNull<MeshInstance3D>("Visuals/Cannon")).IsNotNull();
            AssertThat(playerCombat.GetNodeOrNull<Node3D>("Visuals/HealthBarAnchor")).IsNotNull();

            // Selection ring hidden by default, shown on select, stays hidden on visibility refresh
            Node3D? selectionRing = playerWorker.GetNodeOrNull<Node3D>("Visuals/SelectionRing");
            AssertThat(selectionRing).IsNotNull();
            AssertThat(selectionRing!.Visible).IsFalse();
            playerWorker.SetVisibleToPlayer(true);
            AssertThat(selectionRing.Visible).IsFalse();
            playerWorker.SetSelected(true);
            AssertThat(selectionRing.Visible).IsTrue();
            playerWorker.SetSelected(false);
            AssertThat(selectionRing.Visible).IsFalse();

            // Side colour material overrides differ between Player and Orange and are shared per side
            var playerWorkerMat = playerWorker.GetNodeOrNull<MeshInstance3D>("Visuals/Chassis")?.MaterialOverride as StandardMaterial3D;
            var orangeWorkerMat = orangeWorker.GetNodeOrNull<MeshInstance3D>("Visuals/Chassis")?.MaterialOverride as StandardMaterial3D;
            var playerCombatMat = playerCombat.GetNodeOrNull<MeshInstance3D>("Visuals/Chassis")?.MaterialOverride as StandardMaterial3D;
            var orangeCombatMat = orangeCombat.GetNodeOrNull<MeshInstance3D>("Visuals/Chassis")?.MaterialOverride as StandardMaterial3D;

            AssertThat(playerWorkerMat).IsNotNull();
            AssertThat(orangeWorkerMat).IsNotNull();
            AssertThat(playerCombatMat).IsSame(playerWorkerMat);
            AssertThat(orangeCombatMat).IsSame(orangeWorkerMat);
            AssertThat(playerWorkerMat!.AlbedoColor).IsEqual(Color.Color8(35, 167, 193, 255));
            AssertThat(orangeWorkerMat!.AlbedoColor).IsEqual(Color.Color8(234, 112, 52, 255));
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MatchControllerSoloAndLanProxySpawnsUseDefinitionsAndSideMaterials()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "RobotSpawnFlowHost" });
        Node3D root = new() { Name = "Root" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = ArenaBuilder.BuildArena(root);
            MatchController match = arena.MatchController;

            // Opening workers spawned via MatchController
            SideState? playerSide = match.GetSide(SideId.Cyan);
            AssertThat(playerSide).IsNotNull();
            AssertThat(playerSide!.Robots.Count).IsGreater(0);
            Robot openingWorker = playerSide.Robots[0];
            AssertThat(openingWorker.Definition).IsNotNull();
            AssertThat(openingWorker.Definition!.DefinitionId).IsEqual(RobotIds.Worker);

            // Solo Combat robot spawn
            Robot soloCombat = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, new Vector3(-18f, 0f, -18f));
            AssertThat(soloCombat.Definition).IsNotNull();
            AssertThat(soloCombat.Definition!.DefinitionId).IsEqual(RobotIds.CombatRobot);
            AssertThat(soloCombat.Combat).IsNotNull();
            AssertThat(soloCombat.IsRemoteView).IsFalse();

            // LAN Guest proxy spawn
            Robot proxyCombat = match.GuestViews.ShowRobot(TestViews.Robot(999, SideId.Orange, RobotIds.CombatRobot, new Vector3(18f, 0f, 18f)));
            AssertThat(proxyCombat.Definition).IsNotNull();
            AssertThat(proxyCombat.Definition!.DefinitionId).IsEqual(RobotIds.CombatRobot);
            AssertThat(proxyCombat.IsRemoteView).IsTrue();
            var proxyMat = proxyCombat.GetNodeOrNull<MeshInstance3D>("Visuals/Chassis")?.MaterialOverride as StandardMaterial3D;
            AssertThat(proxyMat).IsNotNull();
            AssertThat(proxyMat!.AlbedoColor).IsEqual(Color.Color8(234, 112, 52, 255));
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static RobotDefinition[] AuthoredDefinitions() =>
        ResourceLoader.Load<RobotCatalogResource>("res://Game/Data/robot_catalog.tres").Robots;
}
