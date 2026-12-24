using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Tools;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>Space centers the camera once on the selection, or on the HQ when nothing is selected.</summary>
[TestSuite]
public sealed class CameraFocusTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task SpaceCentersOnSelectedRobotsThenSelectedBuildingThenHq()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "CameraFocusRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            RtsCameraController cam = arena.CameraController;
            cam.InitializeForMatch(match);
            SelectionManager selection = arena.PlayerInput.Selection;
            Vector3 playerHq = new(arena.Map.PlayerHq.X, 0f, arena.Map.PlayerHq.Z);

            // Robots selected: the centroid of the selected Robots.
            Robot a = match.SpawnRobot(SideId.Cyan, RobotIds.Worker, new Vector3(-6f, 0f, 4f));
            Robot b = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, new Vector3(2f, 0f, 8f));
            selection.ReplaceWithRobots(new[] { a, b });
            cam.CenterOn(playerHq);
            cam.CenterOnSelectionOrHq();
            Vector3 centroid = (a.GlobalPosition + b.GlobalPosition) / 2f;
            AssertThat(cam.FocusPoint.X).IsEqualApprox(centroid.X, 0.01f);
            AssertThat(cam.FocusPoint.Z).IsEqualApprox(centroid.Z, 0.01f);

            // It centers once: moving the Robots afterwards doesn't move the camera.
            Vector3 focused = cam.FocusPoint;
            a.GlobalPosition += new Vector3(10f, 0f, 0f);
            await runner.SimulateFrames(2);
            AssertThat(cam.FocusPoint).IsEqual(focused);

            // A building selected: that building.
            Building hq = arena.PlayerHq;
            Building enemyHq = arena.OrangeHq;
            selection.SelectSingleBuilding(enemyHq);
            cam.CenterOnSelectionOrHq();
            AssertThat(cam.FocusPoint.X).IsEqualApprox(enemyHq.GlobalPosition.X, 0.01f);
            AssertThat(cam.FocusPoint.Z).IsEqualApprox(enemyHq.GlobalPosition.Z, 0.01f);

            // Nothing selected: the HQ, as before.
            selection.Clear();
            cam.CenterOnSelectionOrHq();
            AssertThat(cam.FocusPoint).IsEqual(new Vector3(hq.GlobalPosition.X, 0f, hq.GlobalPosition.Z));
            AssertThat(cam.FocusPoint).IsEqual(playerHq);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
