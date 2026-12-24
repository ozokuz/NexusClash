using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Tools;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>I cycles through Idle Robots one at a time and centers the camera; Shift+I selects all of them.</summary>
[TestSuite]
public sealed class IdleFinderTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task ICyclesIdleRobotsAndCentersCamera()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "IdleFinderRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await StartMatchAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            SelectionManager selection = input.Selection;
            RtsCameraController camera = arena.CameraController;
            (Robot a, Robot b) = SpawnTwoIdleCombatRobots(match);

            AssertThat(input.HandleHotkey(ControlBindings.FindIdleRobots, shiftHeld: false, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(selection.SelectedRobots.Count).IsEqual(1);
            AssertThat(selection.SelectedRobots[0]).IsEqual(a);
            AssertThat(camera.FocusPoint.X).IsEqualApprox(a.GlobalPosition.X, 0.01f);
            AssertThat(camera.FocusPoint.Z).IsEqualApprox(a.GlobalPosition.Z, 0.01f);

            input.HandleHotkey(ControlBindings.FindIdleRobots, shiftHeld: false, match);
            match.RunTicks(1);
            AssertThat(selection.SelectedRobots[0]).IsEqual(b);
            AssertThat(camera.FocusPoint.X).IsEqualApprox(b.GlobalPosition.X, 0.01f);

            input.HandleHotkey(ControlBindings.FindIdleRobots, shiftHeld: false, match);
            match.RunTicks(1);
            AssertThat(selection.SelectedRobots[0]).IsEqual(a);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task ShiftISelectsAllIdleRobots()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "IdleFinderRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await StartMatchAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            SelectionManager selection = input.Selection;
            (Robot a, Robot b) = SpawnTwoIdleCombatRobots(match);

            AssertThat(input.HandleHotkey(ControlBindings.FindIdleRobots, shiftHeld: true, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(selection.SelectedRobots.Count).IsEqual(2);
            AssertThat(selection.SelectedRobots.Contains(a)).IsTrue();
            AssertThat(selection.SelectedRobots.Contains(b)).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task IWithNoIdleRobotsKeepsSelection()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "IdleFinderRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await StartMatchAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            KeepStartingRobotsBusy(match);
            input.Selection.SelectSingleRobot(match.GetRobots(SideId.Cyan)[0]);

            AssertThat(input.HandleHotkey(ControlBindings.FindIdleRobots, shiftHeld: false, match)).IsFalse();
            match.RunTicks(1);
            AssertThat(input.HandleHotkey(ControlBindings.FindIdleRobots, shiftHeld: true, match)).IsFalse();
            match.RunTicks(1);
            AssertThat(input.Selection.SelectedRobots.Count).IsEqual(1);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    /// <summary>Sends the starting Robots on a long walk, then spawns two Idle Combat robots away from the HQ.</summary>
    private static (Robot A, Robot B) SpawnTwoIdleCombatRobots(MatchController match)
    {
        KeepStartingRobotsBusy(match);
        Robot a = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, new Vector3(10f, 0f, 20f));
        Robot b = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, new Vector3(16f, 0f, 26f));
        return (a, b);
    }

    private static void KeepStartingRobotsBusy(MatchController match)
    {
        List<Robot> starting = new(match.GetRobots(SideId.Cyan));
        RobotCommandService.IssueMoveOrder(starting, new Vector3(30f, 0f, 30f));
        match.RunTicks(1);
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
