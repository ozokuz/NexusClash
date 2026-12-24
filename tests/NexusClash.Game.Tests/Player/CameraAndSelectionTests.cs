using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

[TestSuite]
public sealed class CameraAndSelectionTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task CameraMatchesUnityFovPitchLimitsPanEdgePanZoomAndCenterOnHq()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "CameraRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            arena.MatchController.InitializeMatch();
            RtsCameraController cam = arena.CameraController;
            cam.InitializeForMatch(arena.MatchController);

            // 55° pitch, 50° FOV, perspective, centered on PlayerHQ and facing the Map centre.
            AssertThat(cam.Projection).IsEqual(Camera3D.ProjectionType.Perspective);
            AssertThat(cam.Fov).IsEqualApprox(50f, 0.01f);
            AssertThat(cam.PitchDegrees).IsEqualApprox(55f, 0.01f);
            AssertThat(cam.CurrentZoomDistance).IsEqualApprox(30f, 0.01f);
            Vector3 playerHq = new(arena.Map.PlayerHq.X, 0f, arena.Map.PlayerHq.Z);
            AssertThat(cam.FocusPoint).IsEqual(playerHq);
            AssertThat(cam.StartHeadingDegrees).IsEqualApprox(StartHeading.FromHq(playerHq), 0.01f);
            AssertThat(cam.HeadingDegrees).IsEqualApprox(cam.StartHeadingDegrees, 0.01f);
            AssertLooksToward(cam, Vector3.Zero - playerHq);
            AssertThat(cam.MinPanBounds).IsEqual(new Vector2(-46f, -46f));
            AssertThat(cam.MaxPanBounds).IsEqual(new Vector2(46f, 46f));

            // WASD pan moves focus screen-up, toward the Map centre, and clamps to arena bounds.
            float startDistance = cam.FocusPoint.Length();
            cam.ApplyPanDelta(new Vector2(0f, 1f), 0.5f);
            AssertThat(cam.FocusPoint.Length()).IsLess(startDistance - 5f);

            cam.ApplyPanDelta(new Vector2(0f, 1f), 10f);
            AssertThat(cam.FocusPoint.X).IsLessEqual(46.001f);
            AssertThat(cam.FocusPoint.Z).IsLessEqual(46.001f);

            // Space / CenterOnPlayerHq returns to HQ.
            cam.CenterOnPlayerHq();
            AssertThat(cam.FocusPoint).IsEqual(playerHq);

            // Zoom clamps to [14, 56].
            cam.ApplyZoomDelta(100f);
            AssertThat(cam.CurrentZoomDistance).IsEqualApprox(14f, 0.01f);
            cam.ApplyZoomDelta(-100f);
            AssertThat(cam.CurrentZoomDistance).IsEqualApprox(56f, 0.01f);

            // Edge pan direction computation.
            Vector2 vp = new(1280f, 720f);
            AssertThat(cam.ComputeEdgePanDirection(new Vector2(640f, 360f), vp)).IsEqual(Vector2.Zero);
            AssertThat(cam.ComputeEdgePanDirection(new Vector2(4f, 360f), vp)).IsEqual(new Vector2(-1f, 0f));
            AssertThat(cam.ComputeEdgePanDirection(new Vector2(1276f, 4f), vp)).IsEqual(new Vector2(1f, 1f));
            AssertThat(cam.ComputeEdgePanDirection(new Vector2(-5f, 360f), vp)).IsEqual(Vector2.Zero);

            // The Orange side starts on its own HQ, facing the Map centre from there.
            arena.MatchController.SetLocalSide(SideId.Orange);
            cam.InitializeForMatch(arena.MatchController);
            Vector3 orangeHq = new(arena.Map.OrangeHq.X, 0f, arena.Map.OrangeHq.Z);
            AssertThat(cam.FocusPoint).IsEqual(orangeHq);
            AssertThat(cam.StartHeadingDegrees).IsEqualApprox(StartHeading.FromHq(orangeHq), 0.01f);
            AssertLooksToward(cam, Vector3.Zero - orangeHq);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task CameraRotatesAroundItsFocusPanFollowsAndHomeResets()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "CameraRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            arena.MatchController.InitializeMatch();
            RtsCameraController cam = arena.CameraController;
            cam.InitializeForMatch(arena.MatchController);
            cam.CenterOn(Vector3.Zero);
            float start = cam.StartHeadingDegrees;
            float height = cam.GlobalPosition.Y;
            float distance = cam.GlobalPosition.DistanceTo(cam.FocusPoint);

            // Turning keeps the focus, tilt, height and zoom; positive degrees turn the view left.
            cam.ApplyRotationDelta(90f);
            AssertThat(cam.HeadingDegrees).IsEqualApprox(Mathf.PosMod(start + 90f, 360f), 0.01f);
            AssertThat(cam.FocusPoint).IsEqual(Vector3.Zero);
            AssertThat(cam.GlobalPosition.Y).IsEqualApprox(height, 0.001f);
            AssertThat(cam.GlobalPosition.DistanceTo(cam.FocusPoint)).IsEqualApprox(distance, 0.001f);
            float startRad = Mathf.DegToRad(start);
            Vector3 startForward = new(Mathf.Sin(startRad), 0f, Mathf.Cos(startRad));
            Vector3 startRight = startForward.Cross(Vector3.Up);
            AssertLooksToward(cam, -startRight);

            // Screen-up panning follows the new heading.
            cam.ApplyPanDelta(new Vector2(0f, 1f), 0.25f);
            AssertThat(cam.FocusPoint.Normalized().Dot(-startRight)).IsGreater(0.99f);

            // Home turns back to the Start heading; Space only re-centres.
            cam.ApplyRotationDelta(-200f);
            cam.CenterOnPlayerHq();
            AssertThat(cam.HeadingDegrees).IsNotEqual(start);
            cam.ResetHeading();
            AssertThat(cam.HeadingDegrees).IsEqualApprox(start, 0.01f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ControlBindingsRegistersInputMapActionsAndBuildingKeys()
    {
        ControlBindings.EnsureInputMapActions();

        AssertThat(InputMap.HasAction(ControlBindings.ActionCameraPanUp)).IsTrue();
        AssertThat(InputMap.HasAction(ControlBindings.ActionCameraPanDown)).IsTrue();
        AssertThat(InputMap.HasAction(ControlBindings.ActionCameraPanLeft)).IsTrue();
        AssertThat(InputMap.HasAction(ControlBindings.ActionCameraPanRight)).IsTrue();
        AssertThat(InputMap.HasAction(ControlBindings.ActionCameraCenterHq)).IsTrue();
        AssertThat(InputMap.HasAction(ControlBindings.ActionCameraRotateLeft)).IsTrue();
        AssertThat(InputMap.HasAction(ControlBindings.ActionCameraRotateRight)).IsTrue();
        AssertThat(InputMap.HasAction(ControlBindings.ActionCameraResetHeading)).IsTrue();
        AssertThat(ControlBindings.KeyLabel(ControlBindings.CameraRotateLeft)).IsEqual(",");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.CameraResetHeading)).IsEqual("Home");
        AssertThat(InputMap.HasAction(ControlBindings.ActionSelectCombatRobots)).IsTrue();

        AssertThat(ControlBindings.TryGetBuildingForKey(Key.Key1, BuildingCatalog.Default.Buildable, out DefinitionId first)).IsTrue();
        AssertThat(first).IsEqual(BuildingIds.WoodStation);
        AssertThat(ControlBindings.PickBuildingKey(BuildingIds.Turret, BuildingCatalog.Default.Buildable)).IsEqual(Key.Key7);
        AssertThat(ControlBindings.KeyLabel(Key.Key3)).IsEqual("3");
        AssertThat(ControlBindings.Sections.Count).IsEqual(7);
        AssertThat(InputMap.HasAction(ControlBindings.ActionBuildMenu)).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task SelectionClickShiftBoxAndRightClickMoveOrdersWork()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "SelectionRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            arena.MatchController.InitializeMatch();
            arena.CameraController.InitializeForMatch(arena.MatchController);
            await runner.SimulateFrames(1);

            HumanPlayerInput input = arena.PlayerInput;
            SelectionManager sel = input.Selection;
            IReadOnlyList<Robot> workers = arena.MatchController.GetRobots(SideId.Cyan);

            // Single selection + Shift toggle
            sel.SelectSingleRobot(workers[0]);
            AssertThat(sel.SelectedRobots.Count).IsEqual(1);
            AssertThat(workers[0].IsSelected).IsTrue();

            sel.ToggleRobot(workers[1]);
            AssertThat(sel.SelectedRobots.Count).IsEqual(2);
            AssertThat(workers[1].IsSelected).IsTrue();

            sel.ToggleRobot(workers[0]);
            AssertThat(sel.SelectedRobots.Count).IsEqual(1);
            AssertThat(workers[0].IsSelected).IsFalse();

            // Building selection clears robot selection
            sel.SelectSingleBuilding(arena.PlayerHq);
            AssertThat(sel.HasRobotSelection).IsFalse();
            AssertThat(sel.HasBuildingSelection).IsTrue();
            AssertThat(arena.PlayerHq.IsSelected).IsTrue();

            // Box selection across full viewport selects all 4 friendly opening Workers (and no Orange Workers).
            Vector2 vpSize = arena.CameraController.GetViewport().GetVisibleRect().Size;
            input.PerformBoxSelection(Vector2.Zero, vpSize, shiftHeld: false);
            AssertThat(sel.SelectedRobots.Count).IsEqual(4);
            AssertThat(sel.HasBuildingSelection).IsFalse();
            for (int i = 0; i < sel.SelectedRobots.Count; i++)
            {
                AssertThat(sel.SelectedRobots[i].Side).IsEqual(SideId.Cyan);
            }

            // Right-click move order via HumanPlayerInput moves selected robots.
            MoveOrderResult moveRes = input.IssueMoveOrderForLocalPlayer(sel.SelectedRobots, new Vector3(-20f, 0f, -20f));
            AssertThat(moveRes.AllAccepted).IsTrue();

            // Unreachable move order raises OrderRefused.
            string? refusedMsg = null;
            input.OrderRefused += msg => refusedMsg = msg;
            input.IssueMoveOrderForLocalPlayer(sel.SelectedRobots, new Vector3(300f, 0f, 300f));
            arena.MatchController.RunTicks(1);
            AssertThat(refusedMsg).IsEqual("Destination unreachable");

            // Q hotkey selects Combat robots.
            Robot combat = arena.MatchController.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, new Vector3(-26f, 0f, -26f));
            AssertThat(input.HandleHotkey(Key.Q, shiftHeld: false, arena.MatchController)).IsTrue();
            AssertThat(sel.SelectedRobots.Count).IsEqual(1);
            AssertThat(sel.SelectedRobots[0]).IsEqual(combat);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    /// <summary>The camera's flat forward points along <paramref name="direction"/>.</summary>
    private static void AssertLooksToward(RtsCameraController cam, Vector3 direction)
    {
        Vector3 forward = -cam.GlobalBasis.Z;
        forward = new Vector3(forward.X, 0f, forward.Z).Normalized();
        Vector3 flat = new Vector3(direction.X, 0f, direction.Z).Normalized();
        AssertThat(forward.Dot(flat)).IsGreater(0.999f);
    }
}
