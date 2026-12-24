using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>With two finished HQs, Space (nothing selected) centers on the nearer HQ, and pressing it again toggles to the other.</summary>
[TestSuite]
public sealed class CameraHqToggleTests
{
    private static Vector3 Flat(Node3D node) => new(node.GlobalPosition.X, 0f, node.GlobalPosition.Z);

    [TestCase]
    [RequireGodotRuntime]
    public async Task SpaceCentersOnTheNearerHqThenTogglesBetweenBoth()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "CameraHqToggleRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            RtsCameraController cam = arena.CameraController;
            cam.InitializeForMatch(match);
            arena.PlayerInput.Selection.Clear();

            Building startingHq = arena.PlayerHq;
            Vector3 toward = arena.OrangeHq.GlobalPosition - startingHq.GlobalPosition;
            Vector3 secondSpot = OpenGround.Near(match, startingHq.GlobalPosition + (toward.Normalized() * 30f), 14f);
            Building secondHq = ArenaBuilder.CreateBuildingNode(
                "SecondHq", secondSpot, SideId.Cyan, BuildingIds.Hq, arena.Config, arena.BuildingsRoot,
                startUnderConstruction: false);
            match.RegisterBuilding(secondHq);

            // Looking near the second HQ: Space centers on it, the nearer one.
            cam.CenterOn(Flat(secondHq) + new Vector3(2f, 0f, 2f));
            cam.CenterOnSelectionOrHq();
            AssertThat(cam.FocusPoint).IsEqual(Flat(secondHq));

            // Again: the other HQ; and again: back.
            cam.CenterOnSelectionOrHq();
            AssertThat(cam.FocusPoint).IsEqual(Flat(startingHq));
            cam.CenterOnSelectionOrHq();
            AssertThat(cam.FocusPoint).IsEqual(Flat(secondHq));

            // Panning away near the starting HQ: the nearer HQ again, not a toggle.
            cam.CenterOn(Flat(startingHq) + new Vector3(3f, 0f, -3f));
            cam.CenterOnSelectionOrHq();
            AssertThat(cam.FocusPoint).IsEqual(Flat(startingHq));

            // A destroyed HQ is no longer a Space target.
            MatchStaging.Destroy(secondHq);
            cam.CenterOnSelectionOrHq();
            AssertThat(cam.FocusPoint).IsEqual(Flat(startingHq));
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
