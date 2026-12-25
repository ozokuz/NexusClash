using NexusClash.Simulation.Buildings;
using System.Threading.Tasks;
using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Tests.Systems.Construction;

/// <summary>
/// Building placement input: hotkeys pick, toggle and cancel placement, and the preview shows valid,
/// blocked and waiting-for-Goods spots with cursor feedback, and marks the Idle Units that will
/// step off the footprint. The placement rules themselves are
/// simulation tests (PlacementTests).
/// </summary>
[TestSuite]
public sealed partial class BuildingPlacementTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task PlacementHotkeysOneThroughZeroSelectToggleAndSwitchBuildings()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "PlacementHotkeysScene" });
        Node3D root = new() { Name = "PlacementHotkeysRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            BuildingPlacementController placement = arena.PlacementController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            AssertThat(placement).IsNotNull();
            AssertThat(placement.IsPlacing).IsFalse();

            // B then 1-9 and 0 selects each buildable building type in catalog order (the HQ last).
            DefinitionId[] expected = [.. match.Config.FactionOf(SideId.Cyan).Buildings];
            AssertThat(expected.Length).IsEqual(10);
            for (int i = 0; i < expected.Length; i++)
            {
                input.HandleHotkey(ControlBindings.BuildMenu, shiftHeld: false, match);
                bool handled = input.HandleHotkey(ControlBindings.PickBuilding[i], shiftHeld: false, match);
                AssertThat(handled).IsTrue();
                AssertThat(placement.IsPlacing).IsTrue();
                AssertThat(placement.ActiveBuildingType).IsEqual(expected[i]);
                AssertThat(placement.PreviewObject).IsNotNull();
            }

            // Pressing the currently active hotkey again toggles placement off.
            input.HandleHotkey(ControlBindings.BuildMenu, shiftHeld: false, match);
            bool toggledOff = input.HandleHotkey(ControlBindings.PickBuilding[expected.Length - 1], shiftHeld: false, match);
            AssertThat(toggledOff).IsTrue();
            AssertThat(placement.IsPlacing).IsFalse();
            AssertThat(placement.PreviewObject).IsNull();

            // Escape cancels placement.
            input.HandleHotkey(ControlBindings.BuildMenu, shiftHeld: false, match);
            input.HandleHotkey(ControlBindings.PickBuilding[0], shiftHeld: false, match);
            AssertThat(placement.IsPlacing).IsTrue();
            placement._UnhandledInput(new InputEventKey { Keycode = Key.Escape, Pressed = true });
            AssertThat(placement.IsPlacing).IsFalse();

            // Right-click cancels placement.
            input.HandleHotkey(ControlBindings.BuildMenu, shiftHeld: false, match);
            input.HandleHotkey(ControlBindings.PickBuilding[3], shiftHeld: false, match);
            AssertThat(placement.IsPlacing).IsTrue();
            placement._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true });
            AssertThat(placement.IsPlacing).IsFalse();

            // A Side with one HQ may begin placing a second.
            placement.BeginPlacement(BuildingIds.Hq);
            AssertThat(placement.IsPlacing).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task FreeingTheMatchSceneWhilePlacingABuildingDoesNotCrash()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "PlacementTeardownScene" });
        Node3D stage = new() { Name = "PlacementTeardownStage" };
        runner.Scene().AddChild(stage);

        var nav = NavSceneRoot.Instantiate();
        stage.AddChild(nav);
        await runner.SimulateFrames(2);

        BuildingPlacementController placement = nav.PlacementController;
        placement.BeginPlacement(BuildingIds.Turret);
        AssertThat(placement.IsPlacing).IsTrue();
        Node3D? ghost = placement.PreviewObject;
        AssertThat(ghost).IsNotNull();

        // As a scene change or the capture tool does: remove the match scene, then free it.
        // Freeing the HQs ends the match, which cancels placement mid-removal.
        stage.RemoveChild(nav);
        nav.Free();
        await runner.SimulateFrames(2);

        AssertThat(GodotObject.IsInstanceValid(ghost)).IsFalse();
        stage.GetParent()?.RemoveChild(stage);
        stage.Free();
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task CancellingPlacementWhileTheGhostsParentLeavesTheTreeDoesNotCrash()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "PlacementBusyParentScene" });
        Node3D stage = new() { Name = "PlacementBusyParentStage" };
        runner.Scene().AddChild(stage);

        var nav = NavSceneRoot.Instantiate();
        stage.AddChild(nav);
        await runner.SimulateFrames(2);

        BuildingPlacementController placement = nav.PlacementController;
        placement.BeginPlacement(BuildingIds.Turret);
        Node3D ghost = placement.PreviewObject!;
        Node ghostParent = ghost.GetParent();

        // Anything that ends the match while the match scene leaves the tree (an HQ going away,
        // a LAN disconnect) cancels placement while the ghost's parent is busy removing children.
        var canceller = new CallOnExitTree(placement.CancelPlacement);
        ghostParent.AddChild(canceller);
        ghostParent.MoveChild(canceller, 0);

        stage.RemoveChild(nav);
        AssertThat(placement.IsPlacing).IsFalse();
        nav.Free();
        await runner.SimulateFrames(2);

        AssertThat(GodotObject.IsInstanceValid(ghost)).IsFalse();
        stage.GetParent()?.RemoveChild(stage);
        stage.Free();
    }

    private sealed partial class CallOnExitTree(Action action) : Node
    {
        public override void _ExitTree() => action();
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task PlacementControllerPreviewStatesShiftKeepPlacingAndCursorRefusalFeedback()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "PlacementControllerScene" });
        Node3D root = new() { Name = "PlacementControllerRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            BuildingPlacementController placement = arena.PlacementController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            SideState playerSide = match.GetSide(SideId.Cyan);
            match.AddGoods(playerSide.Side, ShippedGoods.Wood, 200);
            match.AddGoods(playerSide.Side, ShippedGoods.Ore, 200);

            string lastCursorMessage = string.Empty;
            string lastRefusalMessage = string.Empty;
            int cursorHideCount = 0;
            placement.CursorMessageShown += (msg, _) => lastCursorMessage = msg;
            placement.CursorMessageHidden += _ => cursorHideCount++;
            placement.PlacementRefusedAtCursor += (msg, _) => lastRefusalMessage = msg;

            placement.BeginPlacement(BuildingIds.Turret);
            AssertThat(placement.IsPlacing).IsTrue();

            Vector3 openSpot = FindValidSpotNear(match, SideId.Cyan, BuildingIds.Turret, new Vector3(-24f, 0f, -24f), includeCost: true);

            // Valid open spot -> Valid state, preview visible, no cursor message.
            placement.UpdatePreviewAt(openSpot, new Vector2(400f, 300f));
            AssertThat(placement.PreviewState).IsEqual(PlacementPreviewState.Valid);
            AssertThat(placement.PreviewObject!.Visible).IsTrue();
            AssertThat(placement.IsWaitingForGoods).IsFalse();

            // Blocked spot (Player HQ) -> Invalid state + cursor message.
            placement.UpdatePreviewAt(match.PlayerHq!.GlobalPosition, new Vector2(420f, 310f));
            AssertThat(placement.PreviewState).IsEqual(PlacementPreviewState.Invalid);
            AssertThat(lastCursorMessage.Contains("building", StringComparison.OrdinalIgnoreCase)).IsTrue();

            // Shift-confirm (keepPlacing = true) on open spot -> places building and stays in placement mode.
            int buildingsBefore = match.GetBuildings(SideId.Cyan).Count;
            bool shiftPlaced = placement.TryConfirmPlacementAt(openSpot, new Vector2(400f, 300f), keepPlacing: true);
            AssertThat(shiftPlaced).IsTrue();
            match.RunTicks(1);
            AssertThat(match.GetBuildings(SideId.Cyan).Count).IsEqual(buildingsBefore + 1);
            AssertThat(placement.IsPlacing).IsTrue();

            // Clicking the exact same spot again refuses, preserves Stockpile, keeps preview active, emits refusal.
            GoodAmounts stockpileBeforeRefusal = match.GoodsOf(playerSide.Side);
            lastRefusalMessage = string.Empty;
            bool refused = placement.TryConfirmPlacementAt(openSpot, new Vector2(400f, 300f), keepPlacing: false);
            AssertThat(refused).IsFalse();
            AssertThat(placement.IsPlacing).IsTrue();
            AssertThat(match.GoodsOf(playerSide.Side).Equals(stockpileBeforeRefusal)).IsTrue();
            AssertThat(lastRefusalMessage.Contains("building", StringComparison.OrdinalIgnoreCase)).IsTrue();

            // Drain stockpile -> open spot shows WaitingForGoods (amber) and IsWaitingForGoods == true.
            Vector3 secondSpot = FindValidSpotNear(match, SideId.Cyan, BuildingIds.Turret, openSpot + new Vector3(6f, 0f, 0f), includeCost: true);
            match.TrySpendGoods(playerSide.Side, match.GoodsOf(playerSide.Side));
            placement.UpdatePreviewAt(secondSpot, new Vector2(450f, 300f));
            AssertThat(placement.PreviewState).IsEqual(PlacementPreviewState.WaitingForGoods);
            AssertThat(placement.IsWaitingForGoods).IsTrue();
            AssertThat(string.IsNullOrEmpty(placement.MissingGoods)).IsFalse();

            // Restore stockpile and normal confirm (keepPlacing = false) -> places building and exits placement mode.
            match.AddGoods(playerSide.Side, ShippedGoods.Wood, 100);
            match.AddGoods(playerSide.Side, ShippedGoods.Ore, 100);
            bool normalPlaced = placement.TryConfirmPlacementAt(secondSpot, new Vector2(450f, 300f), keepPlacing: false);
            AssertThat(normalPlaced).IsTrue();
            AssertThat(placement.IsPlacing).IsFalse();
            AssertThat(placement.PreviewObject).IsNull();
            AssertThat(cursorHideCount).IsGreater(0);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task TheGhostSnapsToTheBuildGridShowsItsCellsAndTurnsAQuarterWithR()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "PlacementGridScene" });
        Node3D root = new() { Name = "PlacementGridRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            BuildingPlacementController placement = arena.PlacementController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);
            match.AddGoods(SideId.Cyan, ShippedGoods.Wood, 500);
            match.AddGoods(SideId.Cyan, ShippedGoods.Ore, 500);

            placement.BeginPlacement(BuildingIds.RobotFactory);
            Vector3 openSpot = FindValidSpotNear(match, SideId.Cyan, BuildingIds.RobotFactory, new Vector3(-24f, 0f, -24f), includeCost: true);
            placement.UpdatePreviewAt(openSpot + new Vector3(0.3f, 0f, -0.2f), new Vector2(400f, 300f));

            // The 4 by 4 ghost stands on whole cells: its corner is on a cell line of the Build grid.
            BuildGrid grid = match.Simulation!.BuildGrid;
            Vector3 ghost = placement.PreviewObject!.GlobalPosition;
            AssertThat(Mathf.IsEqualApprox(Mathf.PosMod(ghost.X - 2f - grid.Origin.X, 1f), 0f)).IsTrue();
            AssertThat(Mathf.IsEqualApprox(Mathf.PosMod(ghost.Z - 2f - grid.Origin.Y, 1f), 0f)).IsTrue();

            // The overlay draws the footprint's 16 cells, all free, and the ring of 20 round them.
            AssertThat(placement.GridOverlay!.ShownCells.Count).IsEqual(36);
            AssertThat(placement.GridOverlay.ShownCells.Count(cell => cell.IsFootprint)).IsEqual(16);
            AssertThat(placement.GridOverlay.ShownCells.All(cell => !cell.IsFootprint || cell.IsFree)).IsTrue();

            // R turns the ghost a quarter (and does not Rearm); the order carries the turn.
            bool handled = arena.PlayerInput.HandleHotkey(ControlBindings.RotatePlacement, shiftHeld: false, match);
            AssertThat(handled).IsTrue();
            AssertThat(placement.Rotation).IsEqual(BuildRotation.Deg90);
            AssertThat(placement.PreviewObject.Rotation.Y).IsEqualApprox(Mathf.Pi / 2f, 0.001f);
            AssertThat(placement.TryConfirmPlacementAt(openSpot, new Vector2(400f, 300f))).IsTrue();
            match.RunTicks(1);
            AssertThat(match.Simulation.Buildings.Any(building =>
                building.Side == SideId.Cyan && building.IsUnderConstruction && building.Placement.Rotation == BuildRotation.Deg90)).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task ThePreviewMarksYourIdleUnitsThatWillMoveAndStaysRedForAnEnemy()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "PlacementWillMoveScene" });
        Node3D root = new() { Name = "PlacementWillMoveRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            BuildingPlacementController placement = arena.PlacementController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);
            match.AddGoods(SideId.Cyan, ShippedGoods.Wood, 500);
            match.AddGoods(SideId.Cyan, ShippedGoods.Ore, 500);
            string lastCursorMessage = string.Empty;
            placement.CursorMessageShown += (msg, _) => lastCursorMessage = msg;

            // A scout first, so the spots are found with the ground round them in sight.
            match.SpawnUnit(SideId.Cyan, UnitIds.Worker, new Vector3(-24f, 0f, -30f));
            match.RunTicks(1);
            placement.BeginPlacement(BuildingIds.Turret);
            Vector3 openSpot = FindValidSpotNear(match, SideId.Cyan, BuildingIds.Turret, new Vector3(-24f, 0f, -24f), includeCost: true);
            Unit idle = match.SpawnUnit(SideId.Cyan, UnitIds.Worker, openSpot);
            match.RunTicks(1);

            // An Idle Unit of yours on the footprint: the spot is valid, and the Unit shows it will move.
            placement.UpdatePreviewAt(openSpot, new Vector2(400f, 300f));
            AssertThat(placement.PreviewState).IsEqual(PlacementPreviewState.Valid);
            AssertThat(idle.IsMarkedToMove).IsTrue();
            AssertThat(placement.UnitsMarkedToMove.Contains(idle)).IsTrue();

            // Cancelling takes the mark off.
            placement.CancelPlacement();
            AssertThat(idle.IsMarkedToMove).IsFalse();
            placement.BeginPlacement(BuildingIds.Turret);
            placement.UpdatePreviewAt(openSpot, new Vector2(400f, 300f));
            AssertThat(idle.IsMarkedToMove).IsTrue();

            // An enemy there too: the spot is red and blocked by a Unit, and nobody is marked.
            match.SpawnUnit(SideId.Orange, UnitIds.Worker, openSpot + new Vector3(0.6f, 0f, 0f));
            match.RunTicks(1);
            placement.UpdatePreviewAt(openSpot, new Vector2(400f, 300f));
            AssertThat(placement.PreviewState).IsEqual(PlacementPreviewState.Invalid);
            AssertThat(lastCursorMessage).IsEqual("Blocked by Unit");
            AssertThat(idle.IsMarkedToMove).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static Vector3 FindValidSpotNear(
        MatchController match,
        SideId side,
        DefinitionId type,
        Vector3 preferred,
        bool includeCost)
    {
        for (float radius = 0f; radius <= 12f; radius += 1.5f)
        {
            int steps = radius <= 0f ? 1 : 12;
            for (int step = 0; step < steps; step++)
            {
                float angle = step * Mathf.Pi * 2f / steps;
                Vector3 pos = preferred + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                PlacementValidationResult res = BuildingPlacementService.ValidatePlacement(side, type, pos, match);
                if (res.IsValid || (!includeCost && res.Reason == PlacementRejection.InsufficientResources))
                {
                    return pos;
                }
            }
        }

        return preferred;
    }
}
