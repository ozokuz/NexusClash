using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Tools;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>
/// Command groups on the digit keys: Ctrl+digit sets, Shift+digit adds, digit recalls,
/// double-tapping the digit centers the camera, and B then a digit picks a building.
/// </summary>
[TestSuite]
public sealed class CommandGroupsTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task CtrlDigitSavesGroupAndDigitRecallsItWithoutDeadUnits()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "CommandGroupsRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await StartMatchAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            SelectionManager selection = input.Selection;
            IReadOnlyList<Unit> workers = match.GetUnits(SideId.Cyan);
            Unit first = workers[0];
            Unit second = workers[1];
            Unit third = workers[2];

            selection.ReplaceWithUnits(new[] { first, second, third });
            AssertThat(input.HandleHotkey(Key.Key1, shiftHeld: false, match, ctrlHeld: true)).IsTrue();

            selection.Clear();
            MatchStaging.Destroy(second);

            AssertThat(input.HandleHotkey(Key.Key1, shiftHeld: false, match)).IsTrue();
            AssertThat(selection.SelectedUnits.Count).IsEqual(2);
            AssertThat(selection.SelectedUnits.Contains(first)).IsTrue();
            AssertThat(selection.SelectedUnits.Contains(third)).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task ShiftDigitAddsSelectionAndUnitCanBeInSeveralGroups()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "CommandGroupsRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await StartMatchAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            SelectionManager selection = input.Selection;
            IReadOnlyList<Unit> workers = match.GetUnits(SideId.Cyan);

            selection.SelectSingleUnit(workers[0]);
            input.HandleHotkey(Key.Key2, shiftHeld: false, match, ctrlHeld: true);
            input.HandleHotkey(Key.Key3, shiftHeld: false, match, ctrlHeld: true);
            selection.SelectSingleUnit(workers[1]);
            AssertThat(input.HandleHotkey(Key.Key2, shiftHeld: true, match)).IsTrue();

            selection.Clear();
            input.HandleHotkey(Key.Key2, shiftHeld: false, match);
            AssertThat(selection.SelectedUnits.Count).IsEqual(2);
            AssertThat(selection.SelectedUnits.Contains(workers[0])).IsTrue();
            AssertThat(selection.SelectedUnits.Contains(workers[1])).IsTrue();

            input.HandleHotkey(Key.Key3, shiftHeld: false, match);
            AssertThat(selection.SelectedUnits.Count).IsEqual(1);
            AssertThat(selection.SelectedUnits[0]).IsEqual(workers[0]);

            // An empty group recalls nothing and keeps the selection.
            AssertThat(input.HandleHotkey(Key.Key0, shiftHeld: false, match)).IsFalse();
            AssertThat(selection.SelectedUnits.Count).IsEqual(1);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task DoubleTappingDigitCentersCameraOnGroup()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "CommandGroupsRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await StartMatchAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            RtsCameraController camera = arena.CameraController;
            Unit a = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, new Vector3(10f, 0f, 20f));
            Unit b = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, new Vector3(14f, 0f, 24f));
            Vector3 centre = (a.GlobalPosition + b.GlobalPosition) / 2f;

            input.Selection.ReplaceWithUnits(new[] { a, b });
            input.HandleHotkey(Key.Key1, shiftHeld: false, match, ctrlHeld: true);
            input.Selection.Clear();
            camera.CenterOn(new Vector3(-20f, 0f, -20f));
            Vector3 start = camera.FocusPoint;

            AssertThat(input.HandleHotkey(Key.Key1, shiftHeld: false, match)).IsTrue();
            AssertThat(camera.FocusPoint).IsEqual(start);

            AssertThat(input.HandleHotkey(Key.Key1, shiftHeld: false, match)).IsTrue();
            AssertThat(camera.FocusPoint.X).IsEqualApprox(centre.X, 0.01f);
            AssertThat(camera.FocusPoint.Z).IsEqualApprox(centre.Z, 0.01f);
            AssertThat(input.Selection.SelectedUnits.Count).IsEqual(2);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task BThenDigitPicksBuildingAndBareDigitDoesNot()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "CommandGroupsRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await StartMatchAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            BuildingPlacementController placement = arena.PlacementController;

            AssertThat(input.HandleHotkey(Key.Key1, shiftHeld: false, match)).IsFalse();
            AssertThat(placement.IsPlacing).IsFalse();

            AssertThat(input.HandleHotkey(ControlBindings.BuildMenu, shiftHeld: false, match)).IsTrue();
            AssertThat(placement.IsPlacing).IsFalse();
            AssertThat(input.HandleHotkey(Key.Key1, shiftHeld: false, match)).IsTrue();
            AssertThat(placement.IsPlacing).IsTrue();
            AssertThat(placement.ActiveBuildingType).IsEqual(BuildingCatalog.Default.Buildable[0]);

            // B only arms the next key: another key in between drops it.
            placement.CancelPlacement();
            input.HandleHotkey(ControlBindings.BuildMenu, shiftHeld: false, match);
            input.HandleHotkey(ControlBindings.SelectCombatUnits, shiftHeld: false, match);
            AssertThat(input.HandleHotkey(Key.Key2, shiftHeld: false, match)).IsFalse();
            AssertThat(placement.IsPlacing).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static async Task<ArenaBuildResult> StartMatchAsync(ISceneRunner runner, Node3D root)
    {
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
        arena.MatchController.InitializeMatch();
        arena.CameraController.InitializeForMatch(arena.MatchController);
        await runner.SimulateFrames(1);
        return arena;
    }
}
