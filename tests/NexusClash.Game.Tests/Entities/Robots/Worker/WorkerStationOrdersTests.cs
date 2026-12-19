using System.Collections.Generic;
using System.Threading.Tasks;
using System;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Robots;

namespace NexusClash.Tests.Entities.Robots.Worker;

/// <summary>
/// GdUnit4 port of Unity's Editor/WorkerStationOrdersVerifier.cs (#34 / #38 / #48):
/// - Plain right-click Assign to Station (recurring gather-and-deliver, matching cargo unloads first)
/// - Mismatched assignments unloading at the closest matching Station before switching
/// - Alt-right-click one-time Deliver Cargo (replaces prior order, ends idle, destroyed station keeps cargo)
/// - Mixed selections, invalid recipients, and unreachable Workers keeping their active orders
/// - Alt-right-click on under-construction station, HQ, and factory refusing cleanly without cancelling active order
/// - Already-in-reach Worker accepting DeliverCargo and Assign immediately
/// - Cargo preservation when valid interrupting orders (Move, Cancel, Attack) occur
/// </summary>
[TestSuite]
public sealed class WorkerStationOrdersTests
{
    private static Deposit? FindNearestDeposit(MatchController match, RawResourceType type, Vector3 near)
    {
        Deposit? best = null;
        float bestDistSqr = float.MaxValue;
        IReadOnlyList<Deposit> all = match.Deposits;
        for (int i = 0; i < all.Count; i++)
        {
            Deposit d = all[i];
            if (d == null || d.IsDepleted || !d.Visible || d.ResourceType != type)
            {
                continue;
            }

            Vector3 delta = d.GlobalPosition - near;
            delta.Y = 0f;
            float distSqr = delta.LengthSquared();
            if (distSqr < bestDistSqr)
            {
                bestDistSqr = distSqr;
                best = d;
            }
        }

        return best;
    }

    private static Building PlaceTestBuildingNear(
        ArenaBuildResult arena,
        SideId side,
        BuildingType type,
        Vector3 preferredPosition,
        string name,
        bool startUnderConstruction = false)
    {
        IPathfinder mapRid = NavTestHelper.Pathfinder(arena);
        Vector3 pos = preferredPosition;
        if (MoveToTarget.TrySampleNavMesh(mapRid, preferredPosition, 8f, out Vector3 snapped))
        {
            pos = new Vector3(snapped.X, 0f, snapped.Z);
        }

        Building building = ArenaBuilder.CreateBuildingNode(
            name,
            pos,
            side,
            type,
            arena.Config,
            arena.BuildingsRoot,
            startUnderConstruction);
        arena.MatchController.RegisterBuilding(building);
        arena.MatchController.SyncNavigation();
        return building;
    }

    private static void WarpRobot(Robot robot, Vector3 position)
    {
        robot.GlobalPosition = new Vector3(position.X, 0f, position.Z);
        robot.Mover?.Stop();
    }

    private static void ExtractPartialCargo(Robot worker, MatchController match, float gatherSeconds)
    {
        Deposit? target = worker.Worker!.TargetDeposit;
        AssertThat(target).IsNotNull();
        WarpRobot(worker, target!.GetClosestEdgePoint(worker.GlobalPosition));
        worker.Worker.TickWorker(0.1f, match);
        AssertThat(worker.Worker.State).IsEqual(WorkerState.Gathering);
        worker.Worker.TickWorker(gatherSeconds, match);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task AssignToStationUnloadsCargoBeforeGathering()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AssignStationTestScene" });
        Node3D root = new() { Name = "AssignStationRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            string lastNotice = string.Empty;
            input.OrderRefused += msg => lastNotice = msg;

            Deposit? woodDeposit = FindNearestDeposit(match, RawResourceType.Wood, match.PlayerHq!.GlobalPosition);
            Deposit? oreDeposit = FindNearestDeposit(match, RawResourceType.Ore, match.PlayerHq.GlobalPosition);
            AssertThat(woodDeposit).IsNotNull();
            AssertThat(oreDeposit).IsNotNull();

            Robot worker = match.GetRobots(SideId.Cyan)[0];
            WarpRobot(worker, woodDeposit!.GlobalPosition + new Vector3(2.2f, 0f, 0f));

            Building woodStation = PlaceTestBuildingNear(
                arena, SideId.Cyan, BuildingType.WoodStation,
                woodDeposit.GlobalPosition + new Vector3(3.2f, 0f, 2.2f),
                "PlayerWoodStation");
            Building oreStation = PlaceTestBuildingNear(
                arena, SideId.Cyan, BuildingType.OreStation,
                oreDeposit!.GlobalPosition + new Vector3(3.2f, 0f, 2.2f),
                "PlayerOreStation");
            await runner.SimulateFrames(1);

            // 1. Plain right-click (shiftHeld = false) on friendly operational Wood Station starts recurring gathering.
            input.Selection.SelectSingleRobot(worker);
            input.IssueResourceStationRightClickForLocalPlayer(input.Selection.SelectedRobots, woodStation, altHeld: false);
            AssertThat(worker.Worker!.AssignedStation).IsSame(woodStation);
            AssertThat(worker.Worker.IsOneTimeDelivery).IsFalse();
            AssertThat(worker.Worker.State).IsEqual(WorkerState.MovingToDeposit);

            // Extract partial Wood cargo.
            ExtractPartialCargo(worker, match, 3.2f);
            int woodCargo = worker.Worker.CargoAmount;
            AssertThat(woodCargo).IsGreater(0);
            AssertThat(worker.Worker.CargoType).IsEqual(RawResourceType.Wood);

            // Move interrupts gathering and preserves Wood cargo. Reassigning to Wood unloads it first.
            Vector3 moveSpot = woodStation.GlobalPosition + new Vector3(4.5f, 0f, 0f);
            MoveOrderResult moveRes = RobotCommandService.IssueMoveOrder(worker, moveSpot);
            AssertThat(moveRes.AllAccepted).IsTrue();
            AssertThat(worker.Worker.AssignedStation).IsNull();
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Idle);
            AssertThat(worker.Worker.CargoAmount).IsEqual(woodCargo);
            AssertThat(worker.Worker.CargoType).IsEqual(RawResourceType.Wood);

            int woodBeforeUnload = match.GoodsOf(SideId.Cyan).Wood;
            input.IssueResourceStationRightClickForLocalPlayer(input.Selection.SelectedRobots, woodStation, altHeld: false);
            AssertThat(worker.Worker.AssignedStation).IsSame(woodStation);
            AssertThat(worker.Worker.IsOneTimeDelivery).IsFalse();
            AssertThat(worker.Worker.State == WorkerState.MovingToStation || worker.Worker.State == WorkerState.Unloading).IsTrue();

            WarpRobot(worker, woodStation.GetClosestEdgePoint(worker.GlobalPosition));
            worker.Worker.TickWorker(0.1f, match);
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Unloading);
            worker.Worker.TickWorker(2.0f, match);

            AssertThat(match.GoodsOf(SideId.Cyan).Wood).IsEqual(woodBeforeUnload + woodCargo);
            AssertThat(worker.Worker.CargoAmount).IsEqual(0);
            AssertThat(worker.Worker.AssignedStation).IsSame(woodStation);
            AssertThat(worker.Worker.State).IsEqual(WorkerState.MovingToDeposit);

            ExtractPartialCargo(worker, match, 3.2f);
            woodCargo = worker.Worker.CargoAmount;
            AssertThat(woodCargo).IsGreater(0);

            Building nearbyWoodStation = PlaceTestBuildingNear(
                arena, SideId.Cyan, BuildingType.WoodStation,
                match.PlayerHq.GlobalPosition + new Vector3(7f, 0f, 3f),
                "NearbyWoodStation");
            WarpRobot(worker, nearbyWoodStation.GetClosestEdgePoint(worker.GlobalPosition));
            AssertThat(nearbyWoodStation.GetHorizontalDistanceToEdge(worker.GlobalPosition))
                .IsLess(woodStation.GetHorizontalDistanceToEdge(worker.GlobalPosition));

            // Switching to Ore unloads at the closer Wood Station, then starts the Ore job.
            woodBeforeUnload = match.GoodsOf(SideId.Cyan).Wood;
            input.IssueResourceStationRightClickForLocalPlayer(input.Selection.SelectedRobots, oreStation, altHeld: false);
            AssertThat(lastNotice).IsEmpty();
            AssertThat(worker.Worker.AssignedStation).IsSame(nearbyWoodStation);
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Unloading);
            AssertThat(worker.Worker.CargoAmount).IsEqual(woodCargo);
            worker.Worker.TickWorker(2.0f, match);

            AssertThat(match.GoodsOf(SideId.Cyan).Wood).IsEqual(woodBeforeUnload + woodCargo);
            AssertThat(worker.Worker.CargoAmount).IsEqual(0);
            AssertThat(worker.Worker.AssignedStation).IsSame(oreStation);
            AssertThat(worker.Worker.State).IsEqual(WorkerState.MovingToDeposit);
            AssertThat(worker.Worker.TargetDeposit!.ResourceType).IsEqual(RawResourceType.Ore);

            ExtractPartialCargo(worker, match, 3.2f);
            int oreCargo = worker.Worker.CargoAmount;
            AssertThat(oreCargo).IsGreater(0);
            oreStation.TakeDamage(oreStation.MaxHp);
            worker.Worker.TickWorker(0.1f, match); // the Worker notices its lost Station on its next tick

            input.IssueResourceStationRightClickForLocalPlayer(input.Selection.SelectedRobots, woodStation, altHeld: false);
            AssertThat(lastNotice).Contains("No reachable Ore Station");
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Idle);
            AssertThat(worker.Worker.CargoAmount).IsEqual(oreCargo);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task DeliverCargoMixedSelectionDestroyedStationAndUnreachable()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "DeliverCargoTestScene" });
        Node3D root = new() { Name = "DeliverCargoRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            Deposit? woodDeposit = FindNearestDeposit(match, RawResourceType.Wood, match.PlayerHq!.GlobalPosition);
            Deposit? oreDeposit = FindNearestDeposit(match, RawResourceType.Ore, match.PlayerHq.GlobalPosition);
            AssertThat(woodDeposit).IsNotNull();
            AssertThat(oreDeposit).IsNotNull();

            IReadOnlyList<Robot> workers = match.GetRobots(SideId.Cyan);
            AssertThat(workers.Count).IsGreaterEqual(4);
            Robot woodWorker = workers[0];
            Robot emptyWorker = workers[1];
            Robot oreWorker = workers[2];
            Robot unreachableWoodWorker = workers[3];

            WarpRobot(woodWorker, woodDeposit!.GlobalPosition + new Vector3(2.2f, 0f, 0f));
            WarpRobot(unreachableWoodWorker, woodDeposit.GlobalPosition + new Vector3(-2.2f, 0f, 0f));
            WarpRobot(emptyWorker, oreDeposit!.GlobalPosition + new Vector3(2.2f, 0f, 0f));
            WarpRobot(oreWorker, oreDeposit.GlobalPosition + new Vector3(-2.2f, 0f, 0f));

            Building woodStationA = PlaceTestBuildingNear(
                arena, SideId.Cyan, BuildingType.WoodStation,
                woodDeposit.GlobalPosition + new Vector3(3.5f, 0f, 2.5f),
                "WoodStationA");
            Building woodStationB = PlaceTestBuildingNear(
                arena, SideId.Cyan, BuildingType.WoodStation,
                match.PlayerHq.GlobalPosition + new Vector3(7f, 0f, 3f),
                "WoodStationB");
            Building unfinishedWoodStation = PlaceTestBuildingNear(
                arena, SideId.Cyan, BuildingType.WoodStation,
                match.PlayerHq.GlobalPosition + new Vector3(7f, 0f, -3f),
                "UnfinishedWoodStation",
                startUnderConstruction: true);
            Building oreStation = PlaceTestBuildingNear(
                arena, SideId.Cyan, BuildingType.OreStation,
                oreDeposit.GlobalPosition + new Vector3(3.5f, 0f, 2.5f),
                "OreStation");
            await runner.SimulateFrames(1);

            AssertThat(unfinishedWoodStation.IsUnderConstruction).IsTrue();

            AssertThat(RobotCommandService.IssueAssignWorkerOrder(woodWorker, woodStationA).AllAccepted).IsTrue();
            AssertThat(RobotCommandService.IssueAssignWorkerOrder(unreachableWoodWorker, woodStationA).AllAccepted).IsTrue();
            ExtractPartialCargo(woodWorker, match, 3.2f);
            ExtractPartialCargo(unreachableWoodWorker, match, 3.2f);
            int woodCargo = woodWorker.Worker!.CargoAmount;
            int unreachableCargo = unreachableWoodWorker.Worker!.CargoAmount;
            AssertThat(woodCargo).IsGreater(0);
            AssertThat(unreachableCargo).IsGreater(0);

            AssertThat(RobotCommandService.IssueAssignWorkerOrder(emptyWorker, oreStation).AllAccepted).IsTrue();
            AssertThat(RobotCommandService.IssueAssignWorkerOrder(oreWorker, oreStation).AllAccepted).IsTrue();
            ExtractPartialCargo(oreWorker, match, 3.2f);
            int oreCargo = oreWorker.Worker!.CargoAmount;
            AssertThat(oreCargo).IsGreater(0);
            AssertThat(oreWorker.Worker.CargoType).IsEqual(RawResourceType.Ore);
            AssertThat(emptyWorker.Worker!.HasCargo).IsFalse();

            Robot combat = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, match.PlayerHq.GlobalPosition + new Vector3(4f, 0f, 4f));
            AssertThat(RobotCommandService.IssueMoveOrder(combat, match.PlayerHq.GlobalPosition + new Vector3(12f, 0f, 4f)).AllAccepted).IsTrue();

            // Make unreachableWoodWorker unable to path.
            unreachableWoodWorker.Mover!.NavigationEnabled = false;

            // 1. Invalid delivery recipients keep active orders intact.
            DeliverCargoOrderResult unfinishedRes = RobotCommandService.IssueDeliverCargoOrder(woodWorker, unfinishedWoodStation);
            AssertThat(unfinishedRes.AnyAccepted).IsFalse();
            AssertThat(unfinishedRes.FailureReason.Contains("construction", StringComparison.OrdinalIgnoreCase)).IsTrue();
            AssertThat(woodWorker.Worker.AssignedStation).IsSame(woodStationA);
            AssertThat(woodWorker.Worker.State).IsEqual(WorkerState.Gathering);

            DeliverCargoOrderResult hqRes = RobotCommandService.IssueDeliverCargoOrder(woodWorker, match.PlayerHq);
            AssertThat(hqRes.AnyAccepted).IsFalse();
            AssertThat(hqRes.FailureReason.Contains("Resource Station", StringComparison.OrdinalIgnoreCase)).IsTrue();
            AssertThat(woodWorker.Worker.AssignedStation).IsSame(woodStationA);
            AssertThat(woodWorker.Worker.State).IsEqual(WorkerState.Gathering);

            // 2. Alt-right-click woodStationB with mixed selection: ONLY reachable woodWorker takes one-time Deliver Cargo.
            List<Robot> mixedSelection = new() { woodWorker, emptyWorker, oreWorker, unreachableWoodWorker, combat };
            input.Selection.ReplaceWithRobots(mixedSelection);
            input.HandleRightClickTarget(woodStationB.HitBody, woodStationB.GlobalPosition, shiftHeld: false, altHeld: true);

            AssertThat(woodWorker.Worker.AssignedStation).IsSame(woodStationB);
            AssertThat(woodWorker.Worker.IsOneTimeDelivery).IsTrue();
            AssertThat(woodWorker.Worker.State).IsEqual(WorkerState.MovingToStation);
            AssertThat(woodWorker.ActivityLabel.Contains("Delivering", StringComparison.OrdinalIgnoreCase)).IsTrue();

            // Ineligible & unreachable robots keep their active orders.
            AssertThat(emptyWorker.Worker.AssignedStation).IsSame(oreStation);
            AssertThat(emptyWorker.Worker.State).IsEqual(WorkerState.MovingToDeposit);
            AssertThat(oreWorker.Worker.AssignedStation).IsSame(oreStation);
            AssertThat(oreWorker.Worker.State).IsEqual(WorkerState.Gathering);
            AssertThat(oreWorker.Worker.CargoAmount).IsEqual(oreCargo);
            AssertThat(unreachableWoodWorker.Worker.AssignedStation).IsSame(woodStationA);
            AssertThat(unreachableWoodWorker.Worker.State).IsEqual(WorkerState.Gathering);
            AssertThat(unreachableWoodWorker.Worker.CargoAmount).IsEqual(unreachableCargo);
            AssertThat(combat.Mover!.IsMoving).IsTrue();

            // 3. Complete woodWorker's one-time delivery -> unloads into Stockpile and goes IDLE.
            int woodBefore = match.GoodsOf(SideId.Cyan).Wood;
            WarpRobot(woodWorker, woodStationB.GetClosestEdgePoint(woodWorker.GlobalPosition));
            woodWorker.Worker.TickWorker(0.1f, match);
            AssertThat(woodWorker.Worker.State).IsEqual(WorkerState.Unloading);
            woodWorker.Worker.TickWorker(2.0f, match);

            AssertThat(match.GoodsOf(SideId.Cyan).Wood).IsEqual(woodBefore + woodCargo);
            AssertThat(woodWorker.Worker.CargoAmount).IsEqual(0);
            AssertThat(woodWorker.Worker.State).IsEqual(WorkerState.Idle);
            AssertThat(woodWorker.Worker.AssignedStation).IsNull();
            AssertThat(woodWorker.Worker.IsOneTimeDelivery).IsFalse();

            // 4. Destroyed destination Station during one-time Deliver Cargo leaves Worker Idle keeping its cargo.
            unreachableWoodWorker.Mover.NavigationEnabled = true;
            DeliverCargoOrderResult deliverToB = RobotCommandService.IssueDeliverCargoOrder(unreachableWoodWorker, woodStationB);
            AssertThat(deliverToB.AllAccepted).IsTrue();
            AssertThat(unreachableWoodWorker.Worker.IsOneTimeDelivery).IsTrue();
            AssertThat(unreachableWoodWorker.Worker.AssignedStation).IsSame(woodStationB);

            woodStationB.TakeDamage(woodStationB.MaxHp);
            AssertThat(woodStationB.IsAlive).IsFalse();
            unreachableWoodWorker.Worker.TickWorker(0.1f, match); // noticed on the Worker's next tick
            AssertThat(unreachableWoodWorker.Worker.State).IsEqual(WorkerState.Idle);
            AssertThat(unreachableWoodWorker.Worker.AssignedStation).IsNull();
            AssertThat(unreachableWoodWorker.Worker.IsOneTimeDelivery).IsFalse();
            AssertThat(unreachableWoodWorker.Worker.CargoAmount).IsEqual(unreachableCargo);
            AssertThat(unreachableWoodWorker.Worker.CargoType).IsEqual(RawResourceType.Wood);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task AltRightClickInvalidRecipientsAndAlreadyInReachOrders()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AltInvalidTestScene" });
        Node3D root = new() { Name = "AltInvalidRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            string lastNotice = string.Empty;
            input.OrderRefused += msg => lastNotice = msg;

            Deposit? woodDeposit = FindNearestDeposit(match, RawResourceType.Wood, match.PlayerHq!.GlobalPosition);
            AssertThat(woodDeposit).IsNotNull();

            IReadOnlyList<Robot> workers = match.GetRobots(SideId.Cyan);
            Robot worker = workers[0];
            Robot emptyWorker = workers[1];

            WarpRobot(worker, woodDeposit!.GlobalPosition + new Vector3(2.2f, 0f, 0f));

            Building woodStation = PlaceTestBuildingNear(
                arena, SideId.Cyan, BuildingType.WoodStation,
                woodDeposit.GlobalPosition + new Vector3(3.5f, 0f, 2.5f),
                "PlayerWoodStation");
            Building unfinishedWoodStation = PlaceTestBuildingNear(
                arena, SideId.Cyan, BuildingType.WoodStation,
                match.PlayerHq.GlobalPosition + new Vector3(7f, 0f, -3f),
                "UnfinishedWoodStation",
                startUnderConstruction: true);
            Building metalFactory = PlaceTestBuildingNear(
                arena, SideId.Cyan, BuildingType.MetalFactory,
                match.PlayerHq.GlobalPosition + new Vector3(7f, 0f, 3f),
                "PlayerMetalFactory");
            await runner.SimulateFrames(1);

            AssertThat(RobotCommandService.IssueAssignWorkerOrder(worker, woodStation).AllAccepted).IsTrue();
            ExtractPartialCargo(worker, match, 3.2f);
            int woodCargo = worker.Worker!.CargoAmount;
            AssertThat(woodCargo).IsGreater(0);
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Gathering);

            input.Selection.SelectSingleRobot(worker);

            // 1a. Alt-right-click under-construction friendly Resource Station: refuses without switching to build.
            lastNotice = string.Empty;
            input.HandleRightClickTarget(unfinishedWoodStation.HitBody, unfinishedWoodStation.GlobalPosition, shiftHeld: false, altHeld: true);
            AssertThat(worker.Worker.AssignedStation).IsSame(woodStation);
            AssertThat(worker.Worker.AssignedConstructionSite).IsNull();
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Gathering);
            AssertThat(worker.Worker.CargoAmount).IsEqual(woodCargo);
            AssertThat(lastNotice.Contains("construction", StringComparison.OrdinalIgnoreCase)).IsTrue();

            // 1b. Alt-right-click friendly HQ: refuses without falling through to Move.
            lastNotice = string.Empty;
            input.HandleRightClickTarget(match.PlayerHq.HitBody, match.PlayerHq.GlobalPosition, shiftHeld: false, altHeld: true);
            AssertThat(worker.Worker.AssignedStation).IsSame(woodStation);
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Gathering);
            AssertThat(worker.Worker.CargoAmount).IsEqual(woodCargo);
            AssertThat(worker.Mover!.IsMoving).IsFalse();
            AssertThat(lastNotice.Contains("Resource Station", StringComparison.OrdinalIgnoreCase)).IsTrue();

            // 1c. Alt-right-click friendly Factory: refuses without falling through to Move.
            lastNotice = string.Empty;
            input.HandleRightClickTarget(metalFactory.HitBody, metalFactory.GlobalPosition, shiftHeld: false, altHeld: true);
            AssertThat(worker.Worker.AssignedStation).IsSame(woodStation);
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Gathering);
            AssertThat(worker.Worker.CargoAmount).IsEqual(woodCargo);
            AssertThat(worker.Mover.IsMoving).IsFalse();
            AssertThat(lastNotice.Contains("Resource Station", StringComparison.OrdinalIgnoreCase)).IsTrue();

            // 2. Already-in-reach Worker accepts DeliverCargo and Assign immediately even with NavigationEnabled = false.
            worker.Worker.CancelActiveOrderPreservingCargo();
            WarpRobot(worker, woodStation.GetClosestEdgePoint(worker.GlobalPosition));
            worker.Mover.NavigationEnabled = false;

            DeliverCargoOrderResult inReachDeliver = RobotCommandService.IssueDeliverCargoOrder(worker, woodStation);
            AssertThat(inReachDeliver.AllAccepted).IsTrue();
            AssertThat(worker.Worker.AssignedStation).IsSame(woodStation);
            AssertThat(worker.Worker.IsOneTimeDelivery).IsTrue();
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Unloading);

            worker.Worker.CancelActiveOrderPreservingCargo();
            AssignWorkerOrderResult inReachAssign = RobotCommandService.IssueAssignWorkerOrder(worker, woodStation);
            AssertThat(inReachAssign.AllAccepted).IsTrue();
            AssertThat(worker.Worker.AssignedStation).IsSame(woodStation);
            AssertThat(worker.Worker.IsOneTimeDelivery).IsFalse();
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Unloading);

            worker.Mover.NavigationEnabled = true;
            int woodBeforeUnload = match.GoodsOf(SideId.Cyan).Wood;
            worker.Worker.TickWorker(2.0f, match);
            AssertThat(match.GoodsOf(SideId.Cyan).Wood).IsEqual(woodBeforeUnload + woodCargo);
            AssertThat(worker.Worker.State).IsEqual(WorkerState.MovingToDeposit);

            // Empty Worker already at station edge accepts Assign and heads to Deposit.
            WarpRobot(emptyWorker, woodStation.GetClosestEdgePoint(emptyWorker.GlobalPosition));
            AssignWorkerOrderResult emptyInReachAssign = RobotCommandService.IssueAssignWorkerOrder(emptyWorker, woodStation);
            AssertThat(emptyInReachAssign.AllAccepted).IsTrue();
            AssertThat(emptyWorker.Worker!.State).IsEqual(WorkerState.MovingToDeposit);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task CargoIsPreservedOnInterruptingOrders()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "CargoPreserveTestScene" });
        Node3D root = new() { Name = "CargoPreserveRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            Deposit? woodDeposit = FindNearestDeposit(match, RawResourceType.Wood, match.PlayerHq!.GlobalPosition);
            Robot worker = match.GetRobots(SideId.Cyan)[0];
            WarpRobot(worker, woodDeposit!.GlobalPosition + new Vector3(2.2f, 0f, 0f));

            Building woodStation = PlaceTestBuildingNear(
                arena, SideId.Cyan, BuildingType.WoodStation,
                woodDeposit.GlobalPosition + new Vector3(3.5f, 0f, 2.5f),
                "WoodStation");
            await runner.SimulateFrames(1);

            AssertThat(RobotCommandService.IssueAssignWorkerOrder(worker, woodStation).AllAccepted).IsTrue();
            ExtractPartialCargo(worker, match, 3.2f);
            int cargo = worker.Worker!.CargoAmount;
            AssertThat(cargo).IsGreater(0);

            AssertThat(RobotCommandService.IssueDeliverCargoOrder(worker, woodStation).AllAccepted).IsTrue();
            AssertThat(worker.Worker.IsOneTimeDelivery).IsTrue();

            // Invalid off-map move must NOT interrupt delivery.
            MoveOrderResult invalidMove = RobotCommandService.IssueMoveOrder(worker, new Vector3(999f, 0f, 999f));
            AssertThat(invalidMove.AnyAccepted).IsFalse();
            AssertThat(worker.Worker.IsOneTimeDelivery).IsTrue();
            AssertThat(worker.Worker.AssignedStation).IsSame(woodStation);
            AssertThat(worker.Worker.CargoAmount).IsEqual(cargo);

            // Valid move order interrupts delivery and preserves cargo.
            Vector3 validMoveSpot = woodStation.GlobalPosition + new Vector3(4f, 0f, 0f);
            MoveOrderResult validMove = RobotCommandService.IssueMoveOrder(worker, validMoveSpot);
            AssertThat(validMove.AllAccepted).IsTrue();
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Idle);
            AssertThat(worker.Worker.AssignedStation).IsNull();
            AssertThat(worker.Worker.IsOneTimeDelivery).IsFalse();
            AssertThat(worker.Worker.CargoAmount).IsEqual(cargo);
            AssertThat(worker.Worker.CargoType).IsEqual(RawResourceType.Wood);

            // Shared interruption hook preserves cargo.
            AssertThat(RobotCommandService.IssueDeliverCargoOrder(worker, woodStation).AllAccepted).IsTrue();
            worker.Worker.CancelActiveOrderPreservingCargo();
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Idle);
            AssertThat(worker.Worker.AssignedStation).IsNull();
            AssertThat(worker.Worker.IsOneTimeDelivery).IsFalse();
            AssertThat(worker.Worker.CargoAmount).IsEqual(cargo);

            // Attack order interrupts delivery and preserves cargo.
            AssertThat(RobotCommandService.IssueDeliverCargoOrder(worker, woodStation).AllAccepted).IsTrue();
            Robot enemy = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, woodStation.GlobalPosition + new Vector3(5f, 0f, 3f));
            enemy.SetVisibleToPlayer(true);

            AttackOrderResult attackRes = RobotCommandService.IssueAttackOrder(worker, enemy, match);
            AssertThat(attackRes.AllAccepted).IsTrue();
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Attacking);
            AssertThat(worker.Worker.AttackTarget).IsSame(enemy);
            AssertThat(worker.Worker.IsOneTimeDelivery).IsFalse();
            AssertThat(worker.Worker.AssignedStation).IsNull();
            AssertThat(worker.Worker.CargoAmount).IsEqual(cargo);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
