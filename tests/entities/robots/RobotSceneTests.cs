using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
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
        RobotDefinition? workerDef = BuildingCatalog.GetRobotDefinition(RobotType.Worker);
        RobotDefinition? combatDef = BuildingCatalog.GetRobotDefinition(RobotType.CombatRobot);

        AssertThat(workerDef).IsNotNull();
        AssertThat(workerDef!.Scene).IsNotNull();
        AssertThat(workerDef.Scene!.ResourcePath).IsEqual("res://game/entities/robots/worker/worker.tscn");

        AssertThat(combatDef).IsNotNull();
        AssertThat(combatDef!.Scene).IsNotNull();
        AssertThat(combatDef.Scene!.ResourcePath).IsEqual("res://game/entities/robots/combat_robot/combat_robot.tscn");

        PackedScene? baseScene = ResourceLoader.Load<PackedScene>("res://game/entities/robots/robot.tscn");
        AssertThat(baseScene).IsNotNull();
    }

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
                SideId.Cyan, RobotType.Worker, new Vector3(-2f, 0f, 0f), 0f, config, root);
            Robot orangeWorker = ArenaBuilder.CreateRobotNode(
                SideId.Orange, RobotType.Worker, new Vector3(2f, 0f, 0f), 0f, config, root);
            Robot playerCombat = ArenaBuilder.CreateRobotNode(
                SideId.Cyan, RobotType.CombatRobot, new Vector3(-2f, 0f, 3f), 0f, config, root);
            Robot orangeCombat = ArenaBuilder.CreateRobotNode(
                SideId.Orange, RobotType.CombatRobot, new Vector3(2f, 0f, 3f), 0f, config, root);

            // Definitions received on scene root
            AssertThat(playerWorker.Definition).IsNotNull();
            AssertThat(playerWorker.Definition!.Type).IsEqual(RobotType.Worker);
            AssertThat(playerCombat.Definition).IsNotNull();
            AssertThat(playerCombat.Definition!.Type).IsEqual(RobotType.CombatRobot);

            // Exported behaviour and movement wiring
            AssertThat(playerWorker.Mover).IsNotNull();
            AssertThat(playerWorker.Mover!.Agent).IsNotNull();
            AssertThat(playerWorker.Mover.Agent!.AvoidanceEnabled).IsFalse();
            AssertThat(playerWorker.Mover.Agent.Radius).IsEqualApprox(0.45f, 0.001f);
            AssertThat(playerWorker.Mover.Agent.Height).IsEqualApprox(1.4f, 0.001f);
            AssertThat(playerWorker.Worker).IsNotNull();
            AssertThat(playerWorker.Combat).IsNull();
            AssertThat(playerWorker.HealthBarHeight).IsEqualApprox(1.75f, 0.001f);

            AssertThat(playerCombat.Mover).IsNotNull();
            AssertThat(playerCombat.Mover!.Agent).IsNotNull();
            AssertThat(playerCombat.Mover.Agent!.AvoidanceEnabled).IsFalse();
            AssertThat(playerCombat.Mover.Agent.Radius).IsEqualApprox(0.5f, 0.001f);
            AssertThat(playerCombat.Mover.Agent.Height).IsEqualApprox(1.5f, 0.001f);
            AssertThat(playerCombat.Combat).IsNotNull();
            AssertThat(playerCombat.Worker).IsNull();
            AssertThat(playerCombat.HealthBarHeight).IsEqualApprox(1.95f, 0.001f);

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
            StandardMaterial3D? playerWorkerMat = playerWorker.GetNodeOrNull<MeshInstance3D>("Visuals/Chassis")?.MaterialOverride as StandardMaterial3D;
            StandardMaterial3D? orangeWorkerMat = orangeWorker.GetNodeOrNull<MeshInstance3D>("Visuals/Chassis")?.MaterialOverride as StandardMaterial3D;
            StandardMaterial3D? playerCombatMat = playerCombat.GetNodeOrNull<MeshInstance3D>("Visuals/Chassis")?.MaterialOverride as StandardMaterial3D;
            StandardMaterial3D? orangeCombatMat = orangeCombat.GetNodeOrNull<MeshInstance3D>("Visuals/Chassis")?.MaterialOverride as StandardMaterial3D;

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
            AssertThat(openingWorker.Definition!.Type).IsEqual(RobotType.Worker);

            // Solo Combat robot spawn
            Robot soloCombat = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, new Vector3(-18f, 0f, -18f));
            AssertThat(soloCombat.Definition).IsNotNull();
            AssertThat(soloCombat.Definition!.Type).IsEqual(RobotType.CombatRobot);
            AssertThat(soloCombat.Combat).IsNotNull();
            AssertThat(soloCombat.IsNetworkProxy).IsFalse();

            // LAN Guest proxy spawn
            Robot proxyCombat = match.SpawnReplicatedRobotProxy(999, SideId.Orange, RobotType.CombatRobot, new Vector3(18f, 0f, 18f), 0f);
            AssertThat(proxyCombat.Definition).IsNotNull();
            AssertThat(proxyCombat.Definition!.Type).IsEqual(RobotType.CombatRobot);
            AssertThat(proxyCombat.IsNetworkProxy).IsTrue();
            StandardMaterial3D? proxyMat = proxyCombat.GetNodeOrNull<MeshInstance3D>("Visuals/Chassis")?.MaterialOverride as StandardMaterial3D;
            AssertThat(proxyMat).IsNotNull();
            AssertThat(proxyMat!.AlbedoColor).IsEqual(Color.Color8(234, 112, 52, 255));
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
