using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Units;

/// <summary>Verifies editor-authored Unit base and derived scenes, Definition spawning, and side materials.</summary>
[TestSuite]
public sealed class UnitSceneTests
{
    private static readonly string[] _heldInFront = ["Visor", "Cannon", "Shield", "ShieldBoss", "Sword", "Hilt", "Staff", "StaffOrb", "Gear", "GearSideColor"];

    [TestCase]
    [RequireGodotRuntime]
    public void UnitDefinitionsPointAtAuthoredInheritedScenes()
    {
        UnitDefinition? workerDef = UnitCatalog.Default.Find(UnitIds.Worker);
        UnitDefinition? combatDef = UnitCatalog.Default.Find(UnitIds.CombatRobot);

        AssertThat(workerDef).IsNotNull();
        AssertThat(workerDef!.Scene).IsNotNull();
        AssertThat(workerDef.Scene!.ResourcePath).IsEqual("res://Game/Entities/Units/Worker/worker.tscn");

        AssertThat(combatDef).IsNotNull();
        AssertThat(combatDef!.Scene).IsNotNull();
        AssertThat(combatDef.Scene!.ResourcePath).IsEqual("res://Game/Entities/Units/CombatRobot/combat_robot.tscn");

        PackedScene? baseScene = ResourceLoader.Load<PackedScene>("res://Game/Entities/Units/unit.tscn");
        AssertThat(baseScene).IsNotNull();
    }

    /// <summary>
    /// The limits: half a cell (ADR 0016), and three quarters of one for a Hero (ADR 0019). A Unit meant to be wider
    /// is a new decision: this test should fail when one is added, and get an exception made on purpose.
    /// </summary>
    [TestCase]
    [RequireGodotRuntime]
    public void AnAuthoredUnitIsAtMostHalfABuildGridCellWideAndAHeroThreeQuarters()
    {
        UnitDefinition[] definitions = AuthoredDefinitions();

        AssertThat(definitions.Length).IsGreater(0);
        foreach (UnitDefinition definition in definitions)
        {
            AssertThat(definition.Radius * 2f)
                .OverrideFailureMessage($"{definition.DisplayName} is {definition.Radius * 2f} m wide")
                .IsLessEqual(BuildGrid.CellSize * (definition.IsHero ? 0.75f : 0.5f));
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EveryUnitIsDrawnAsWideAsItIsInTheSimulation()
    {
        foreach (UnitDefinition definition in AuthoredDefinitions())
        {
            Unit unit = definition.Scene!.Instantiate<Unit>();
            try
            {
                float left = float.MaxValue;
                float right = float.MinValue;
                foreach (MeshInstance3D mesh in BodyMeshes(unit))
                {
                    Aabb box = mesh.Transform * mesh.GetAabb();
                    left = Mathf.Min(left, box.Position.X);
                    right = Mathf.Max(right, box.End.X);
                }

                // A Hero's gear may reach past its body, so it is drawn about as wide or wider.
                float width = right - left;
                float shown = definition.IsHero ? Mathf.Min(width, definition.Radius * 2f) : width;
                AssertThat(shown)
                    .OverrideFailureMessage($"{definition.DisplayName} is drawn {width} m wide, but is {definition.Radius * 2f} m wide")
                    .IsEqualApprox(definition.Radius * 2f, definition.IsHero ? 0.02f : 0.005f);
            }
            finally
            {
                unit.Free();
            }
        }
    }

    /// <summary>
    /// Avoidance keeps a Unit its radius off walls whichever way it faces, so a body with corners further
    /// out would show inside buildings. The Visor, the Weapon and shield a Unit
    /// holds in front of it, and a Hero's arms and gear stick out of the body on purpose.
    /// </summary>
    [TestCase]
    [RequireGodotRuntime]
    public void EveryUnitsBodyIsDrawnInsideItsRadiusWhicheverWayItFaces()
    {
        foreach (UnitDefinition definition in AuthoredDefinitions())
        {
            Unit unit = definition.Scene!.Instantiate<Unit>();
            try
            {
                foreach (MeshInstance3D mesh in BodyMeshes(unit).Where(mesh => !_heldInFront.Contains(mesh.Name.ToString())))
                {
                    float reach = mesh.Mesh.GetFaces().Select(vertex => mesh.Transform * vertex).Max(vertex => new Vector2(vertex.X, vertex.Z).Length());
                    AssertThat(reach)
                        .OverrideFailureMessage($"{definition.DisplayName}'s {mesh.Name} reaches {reach} m out, past its radius of {definition.Radius} m")
                        .IsLessEqual(definition.Radius + 0.001f);
                }
            }
            finally
            {
                unit.Free();
            }
        }
    }

    /// <summary>The meshes a Unit's body is made of: right under Visuals, or in the model a Hero has there.</summary>
    private static IEnumerable<MeshInstance3D> BodyMeshes(Unit unit)
    {
        Node3D visuals = unit.GetNode<Node3D>("Visuals");
        Node body = visuals.GetNodeOrNull("Model") ?? visuals;
        return body.GetChildren().OfType<MeshInstance3D>().Where(mesh => !IsGroundRing(mesh));
    }

    /// <summary>The selection and "will move" rings lie on the ground round a Unit, not on its body.</summary>
    private static bool IsGroundRing(MeshInstance3D mesh) => mesh.Name == "SelectionRing" || mesh.Name == "WillMoveRing" || mesh.Name == "ConditionRing";

    [TestCase]
    [RequireGodotRuntime]
    public void SpawnedUnitsReceiveDefinitionWireExportedChildrenAndApplySideMaterials()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "UnitSceneTestHost" });
        Node3D root = new() { Name = "Root" };
        runner.Scene().AddChild(root);

        try
        {
            MatchConfig config = new();

            Unit playerWorker = ArenaBuilder.CreateUnitNode(
                SideId.Cyan, UnitIds.Worker, new Vector3(-2f, 0f, 0f), 0f, config, root);
            Unit orangeWorker = ArenaBuilder.CreateUnitNode(
                SideId.Orange, UnitIds.Worker, new Vector3(2f, 0f, 0f), 0f, config, root);
            Unit playerCombat = ArenaBuilder.CreateUnitNode(
                SideId.Cyan, UnitIds.CombatRobot, new Vector3(-2f, 0f, 3f), 0f, config, root);
            Unit orangeCombat = ArenaBuilder.CreateUnitNode(
                SideId.Orange, UnitIds.CombatRobot, new Vector3(2f, 0f, 3f), 0f, config, root);

            // Definitions received on scene root
            AssertThat(playerWorker.Definition).IsNotNull();
            AssertThat(playerWorker.Definition!.DefinitionId).IsEqual(UnitIds.Worker);
            AssertThat(playerCombat.Definition).IsNotNull();
            AssertThat(playerCombat.Definition!.DefinitionId).IsEqual(UnitIds.CombatRobot);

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
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "UnitSpawnFlowHost" });
        Node3D root = new() { Name = "Root" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = ArenaBuilder.BuildArena(root);
            MatchController match = arena.MatchController;

            // Opening workers spawned via MatchController
            SideState? playerSide = match.GetSide(SideId.Cyan);
            AssertThat(playerSide).IsNotNull();
            AssertThat(playerSide!.Units.Count).IsGreater(0);
            Unit openingWorker = playerSide.Units[0];
            AssertThat(openingWorker.Definition).IsNotNull();
            AssertThat(openingWorker.Definition!.DefinitionId).IsEqual(UnitIds.Worker);

            // Solo Combat robot spawn
            Unit soloCombat = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, new Vector3(-18f, 0f, -18f));
            AssertThat(soloCombat.Definition).IsNotNull();
            AssertThat(soloCombat.Definition!.DefinitionId).IsEqual(UnitIds.CombatRobot);
            AssertThat(soloCombat.Combat).IsNotNull();
            AssertThat(soloCombat.IsRemoteView).IsFalse();

            // LAN Guest proxy spawn
            Unit proxyCombat = match.GuestViews.ShowUnit(TestViews.Unit(999, SideId.Orange, UnitIds.CombatRobot, new Vector3(18f, 0f, 18f)));
            AssertThat(proxyCombat.Definition).IsNotNull();
            AssertThat(proxyCombat.Definition!.DefinitionId).IsEqual(UnitIds.CombatRobot);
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

    private static UnitDefinition[] AuthoredDefinitions() =>
        ResourceLoader.Load<UnitCatalogResource>("res://Game/Data/unit_catalog.tres").Units;
}
