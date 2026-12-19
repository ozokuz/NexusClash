using NexusClash.Simulation.Buildings;
using System.Threading.Tasks;
using System;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Tests.Systems.Construction;

[TestSuite]
public sealed class BuildingPlacementTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task PlacementValidationRejectsInvalidTypesBoundsOverlapsObstaclesAndShortages()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "PlacementValidationScene" });
        Node3D root = new() { Name = "PlacementValidationRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            SideState playerSide = match.GetSide(SideId.Cyan);
            match.AddGoods(playerSide.Side, GoodType.Wood, 200);
            match.AddGoods(playerSide.Side, GoodType.Ore, 200);

            // 1. A second HQ is a buildable type (the limit of two is covered in SecondHqTests).
            PlacementValidationResult hqRes = BuildingPlacementService.ValidatePlacement(
                SideId.Cyan, BuildingType.HQ, Vector3.Zero, match);
            AssertThat(hqRes.Reason).IsNotEqual(PlacementRejection.InvalidBuildingType);

            // 2. Outside playable bounds.
            PlacementValidationResult boundsRes = BuildingPlacementService.ValidatePlacement(
                SideId.Cyan, BuildingType.Turret, new Vector3(47.5f, 0f, 0f), match);
            AssertThat(boundsRes.IsValid).IsFalse();
            AssertThat(boundsRes.Reason).IsEqual(PlacementRejection.OutOfBounds);

            // 3. Blocked by Robot (use a friendly Worker's position).
            Robot worker = match.GetRobots(SideId.Cyan)[0];
            PlacementValidationResult robotRes = BuildingPlacementService.ValidatePlacement(
                SideId.Cyan, BuildingType.Turret, worker.GlobalPosition, match);
            AssertThat(robotRes.IsValid).IsFalse();
            AssertThat(robotRes.Reason).IsEqual(PlacementRejection.BlockedByRobot);

            // 4. Blocked by Building (Player HQ).
            PlacementValidationResult buildingRes = BuildingPlacementService.ValidatePlacement(
                SideId.Cyan, BuildingType.Turret, match.PlayerHq!.GlobalPosition, match);
            AssertThat(buildingRes.IsValid).IsFalse();
            AssertThat(buildingRes.Reason).IsEqual(PlacementRejection.BlockedByBuilding);

            // 5. Blocked by Deposit (the Deposit nearest the Player HQ, with a Worker beside it for sight).
            Deposit? deposit = null;
            for (int i = 0; i < match.Deposits.Count; i++)
            {
                if (deposit == null || match.Deposits[i].GlobalPosition.DistanceTo(match.PlayerHq.GlobalPosition)
                    < deposit.GlobalPosition.DistanceTo(match.PlayerHq.GlobalPosition))
                {
                    deposit = match.Deposits[i];
                }
            }
            AssertThat(deposit).IsNotNull();
            Robot spotter = match.GetRobots(SideId.Cyan)[1];
            MatchStaging.PlaceRobot(spotter, deposit!.GlobalPosition + new Vector3(4f, 0f, 0f));
            match.FogOfWar?.RefreshVisibility();
            PlacementValidationResult depositRes = BuildingPlacementService.ValidatePlacement(
                SideId.Cyan, BuildingType.Turret, deposit.GlobalPosition, match);
            AssertThat(depositRes.IsValid).IsFalse();
            AssertThat(depositRes.Reason).IsEqual(PlacementRejection.BlockedByDeposit);

            // 6. In fog of war: the enemy HQ's surroundings start outside Player sight.
            Vector3 fogSpot = match.OrangeHq!.GlobalPosition.MoveToward(match.PlayerHq.GlobalPosition, 8f);
            PlacementValidationResult fogRes = BuildingPlacementService.ValidatePlacement(
                SideId.Cyan, BuildingType.Turret, fogSpot, match);
            AssertThat(fogRes.IsValid).IsFalse();
            AssertThat(fogRes.Reason).IsEqual(PlacementRejection.InFogOfWar);

            // A box obstacle on otherwise valid, visible ground blocks placement.
            Vector3 obstacleSpot = FindValidSpotNear(match, SideId.Cyan, BuildingType.Turret, match.PlayerHq.GlobalPosition + new Vector3(0f, 0f, 9f), includeCost: false);
            ArenaBuilder.AddBoxObstacleAndSync(arena.MatchController, arena.StaticTerrainRoot, "TestRock", obstacleSpot, new Vector3(2f, 2f, 2f));
            PlacementValidationResult obstacleRes = BuildingPlacementService.ValidatePlacement(
                SideId.Cyan, BuildingType.Turret, obstacleSpot, match);
            AssertThat(obstacleRes.IsValid).IsFalse();
            AssertThat(obstacleRes.Reason).IsEqual(PlacementRejection.BlockedByObstacle);

            // 7. Insufficient resources when Stockpile cannot afford MetalFactory.
            GoodAmounts drain = match.GoodsOf(playerSide.Side);
            match.TrySpendGoods(playerSide.Side, drain);
            Vector3 validSpot = FindValidSpotNear(match, SideId.Cyan, BuildingType.MetalFactory, match.PlayerHq.GlobalPosition + new Vector3(8f, 0f, 0f), includeCost: false);
            PlacementValidationResult costRes = BuildingPlacementService.ValidatePlacement(
                SideId.Cyan, BuildingType.MetalFactory, validSpot, match);
            AssertThat(costRes.IsValid).IsFalse();
            AssertThat(costRes.Reason).IsEqual(PlacementRejection.InsufficientResources);
            AssertThat(costRes.Message.Contains("Need", StringComparison.OrdinalIgnoreCase)).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task PlacingAndDestroyingBuildingRebakesNavigationSynchronouslyOnSameFrame()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "PlacementRebakeScene" });
        Node3D root = new() { Name = "PlacementRebakeRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            SideState playerSide = match.GetSide(SideId.Cyan);
            match.AddGoods(playerSide.Side, GoodType.Wood, 200);
            match.AddGoods(playerSide.Side, GoodType.Ore, 200);
            GoodAmounts beforeCost = match.GoodsOf(playerSide.Side);

            IPathfinder mapRid = NavTestHelper.Pathfinder(arena);
            Building site = VerifierPlacement.PlaceNear(
                match, SideId.Cyan, BuildingType.MetalFactory, new Vector3(-24f, 0f, -24f), "SyncRebakeFactory");
            Vector3 sitePos = site.GlobalPosition;

            // Cost spent up front, starts under construction.
            GoodAmounts cost = match.Config!.GetBuildingCost(BuildingType.MetalFactory);
            AssertThat(match.GoodsOf(playerSide.Side).Wood).IsEqual(beforeCost.Wood - cost.Wood);
            AssertThat(match.GoodsOf(playerSide.Side).Ore).IsEqual(beforeCost.Ore - cost.Ore);
            AssertThat(site.IsUnderConstruction).IsTrue();
            AssertThat(site.ConstructionProgress).IsEqualApprox(0f, 0.001f);

            // SAME FRAME (no SimulateFrames): navigation map must already carve the Construction site footprint.
            Vector3 closestWhilePlaced = NavTestHelper.ClosestPoint(mapRid, sitePos);
            float distWhilePlaced = new Vector2(closestWhilePlaced.X - sitePos.X, closestWhilePlaced.Z - sitePos.Z).Length();
            AssertThat(distWhilePlaced).IsGreater(1.5f);

            // Same-frame placement at the exact same spot must be blocked by building.
            PlacementValidationResult overlapRes = BuildingPlacementService.ValidatePlacement(
                SideId.Cyan, BuildingType.Turret, sitePos, match);
            AssertThat(overlapRes.IsValid).IsFalse();
            AssertThat(overlapRes.Reason).IsEqual(PlacementRejection.BlockedByBuilding);

            // Destroy the Construction site and verify SAME-FRAME synchronous navmesh restoration.
            MatchStaging.Destroy(site);

            Vector3 closestAfterDestroy = NavTestHelper.ClosestPoint(mapRid, sitePos);
            float distAfterDestroy = new Vector2(closestAfterDestroy.X - sitePos.X, closestAfterDestroy.Z - sitePos.Z).Length();
            AssertThat(distAfterDestroy).IsLess(0.35f);

            // Same-frame placement validation at the cleared spot must succeed again.
            PlacementValidationResult clearedRes = BuildingPlacementService.ValidatePlacement(
                SideId.Cyan, BuildingType.Turret, sitePos, match);
            AssertThat(clearedRes.IsValid).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task PlacementHotkeysOneThroughSevenSelectToggleAndSwitchBuildings()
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

            // B then 1-8 selects each buildable building type in catalog order (the HQ last).
            BuildingType[] expected = BuildingCatalog.BuildableTypes;
            AssertThat(expected.Length).IsEqual(8);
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
            bool toggledOff = input.HandleHotkey(ControlBindings.PickBuilding[^1], shiftHeld: false, match);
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
            placement.BeginPlacement(BuildingType.HQ);
            AssertThat(placement.IsPlacing).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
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
            match.AddGoods(playerSide.Side, GoodType.Wood, 200);
            match.AddGoods(playerSide.Side, GoodType.Ore, 200);

            string lastCursorMessage = string.Empty;
            string lastRefusalMessage = string.Empty;
            int cursorHideCount = 0;
            placement.CursorMessageShown += (msg, _) => lastCursorMessage = msg;
            placement.CursorMessageHidden += _ => cursorHideCount++;
            placement.PlacementRefusedAtCursor += (msg, _) => lastRefusalMessage = msg;

            placement.BeginPlacement(BuildingType.Turret);
            AssertThat(placement.IsPlacing).IsTrue();

            Vector3 openSpot = FindValidSpotNear(match, SideId.Cyan, BuildingType.Turret, new Vector3(-24f, 0f, -24f), includeCost: true);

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
            Vector3 secondSpot = FindValidSpotNear(match, SideId.Cyan, BuildingType.Turret, openSpot + new Vector3(6f, 0f, 0f), includeCost: true);
            match.TrySpendGoods(playerSide.Side, match.GoodsOf(playerSide.Side));
            placement.UpdatePreviewAt(secondSpot, new Vector2(450f, 300f));
            AssertThat(placement.PreviewState).IsEqual(PlacementPreviewState.WaitingForGoods);
            AssertThat(placement.IsWaitingForGoods).IsTrue();
            AssertThat(string.IsNullOrEmpty(placement.MissingGoods)).IsFalse();

            // Restore stockpile and normal confirm (keepPlacing = false) -> places building and exits placement mode.
            match.AddGoods(playerSide.Side, GoodType.Wood, 100);
            match.AddGoods(playerSide.Side, GoodType.Ore, 100);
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

    private static Vector3 FindValidSpotNear(
        MatchController match,
        SideId side,
        BuildingType type,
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
