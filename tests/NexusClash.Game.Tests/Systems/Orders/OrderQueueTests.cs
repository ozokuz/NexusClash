using NexusClash.Simulation;
using NexusClash.Tools;
using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Robots;

namespace NexusClash.Tests.Systems.Orders;

/// <summary>
/// The Order queue's input (#137): Shift plus an order gesture appends to each selected Robot's queue,
/// a plain order replaces the current Order and clears the queue, and a refused queued Order is named
/// at the cursor. How queued Orders play out is covered by the simulation tests (QueuedOrderTests,
/// OrderQueueTests).
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class OrderQueueTests
{
    [TestCase]
    public async Task ShiftRightClickAtThreeGroundPointsQueuesTheLastTwo()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "OrderQueueRoot" };
        runner.Scene().AddChild(root);
        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            Robot worker = match.GetRobots(SideId.Cyan)[0];
            input.Selection.SelectSingleRobot(worker);
            Vector3[] points = ThreePointsNear(match, worker.GlobalPosition);

            foreach (Vector3 point in points)
            {
                input.HandleRightClickTarget(root, point, shiftHeld: true);
            }
            match.RunTicks(1);

            // The first click is the current Order, the other two wait in the queue.
            AssertThat(worker.SimulationState!.Queue.Count).IsEqual(2);
            AssertThat(worker.Mover!.IsMoving).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    public async Task APlainRightClickClearsTheQueue()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "OrderQueueRoot" };
        runner.Scene().AddChild(root);
        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            Robot worker = match.GetRobots(SideId.Cyan)[0];
            input.Selection.SelectSingleRobot(worker);
            Vector3[] points = ThreePointsNear(match, worker.GlobalPosition);

            input.HandleRightClickTarget(root, points[0], shiftHeld: true);
            input.HandleRightClickTarget(root, points[1], shiftHeld: true);
            match.RunTicks(1);
            AssertThat(worker.SimulationState!.Queue.Count).IsEqual(1);

            input.HandleRightClickTarget(root, points[2], shiftHeld: false);
            match.RunTicks(1);
            AssertThat(worker.SimulationState!.Queue.Count).IsEqual(0);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    public async Task QueuingAfterAssignToStationIsRefusedAtTheCursor()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "OrderQueueRoot" };
        runner.Scene().AddChild(root);
        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            List<string> refusedAtCursor = new();
            input.OrderRefusedAtCursor += (message, _) => refusedAtCursor.Add(message);
            Building station = LanTestHelper.PlaceOperationalBuilding(
                match, SideId.Cyan, BuildingIds.WoodStation, NearestWoodDeposit(match));
            Robot gatherer = match.GetRobots(SideId.Cyan)[0];
            Robot queuer = match.GetRobots(SideId.Cyan)[1];
            Vector3[] points = ThreePointsNear(match, gatherer.GlobalPosition);

            // A Worker already working a Station refuses a queued Order after it.
            input.Selection.SelectSingleRobot(gatherer);
            input.HandleRightClickTarget(station.HitBody, station.GlobalPosition, shiftHeld: false);
            match.RunTicks(1);
            AssertThat(gatherer.Worker!.AssignedStation).IsSame(station);
            input.HandleRightClickTarget(root, points[0], shiftHeld: true);
            match.RunTicks(1);
            AssertThat(gatherer.SimulationState!.Queue.Count).IsEqual(0);
            AssertThat(gatherer.Worker.AssignedStation).IsSame(station);
            AssertThat(refusedAtCursor.Count).IsEqual(1);

            // Assign to Station can be queued last, but nothing after it.
            input.Selection.SelectSingleRobot(queuer);
            input.HandleRightClickTarget(root, points[1], shiftHeld: true);
            input.HandleRightClickTarget(station.HitBody, station.GlobalPosition, shiftHeld: true);
            match.RunTicks(1);
            AssertThat(queuer.SimulationState!.Queue.Count).IsEqual(1);
            AssertThat(queuer.SimulationState!.Queue.Entries[0].Kind).IsEqual(RobotOrderKind.AssignWorker);
            input.HandleRightClickTarget(root, points[2], shiftHeld: true);
            match.RunTicks(1);
            AssertThat(queuer.SimulationState!.Queue.Count).IsEqual(1);
            AssertThat(refusedAtCursor.Count).IsEqual(2);
            AssertThat(refusedAtCursor[1]).IsEqual(RobotCommandService.QueueAfterLoopingOrderRefusal);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    public async Task ShiftRQueuesRearmAfterTheCurrentOrder()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "OrderQueueRoot" };
        runner.Scene().AddChild(root);
        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            Robot combat = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, match.PlayerHq!.GlobalPosition + new Vector3(4f, 0f, 4f));
            input.Selection.SelectSingleRobot(combat);
            Vector3[] points = ThreePointsNear(match, combat.GlobalPosition);
            input.HandleRightClickTarget(root, points[2], shiftHeld: false);
            match.RunTicks(1);
            AssertThat(combat.Mover!.IsMoving).IsTrue();

            AssertThat(input.HandleHotkey(ControlBindings.RearmCombatRobots, shiftHeld: true, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(combat.SimulationState!.Queue.Count).IsEqual(1);
            AssertThat(combat.SimulationState!.Queue.Entries[0].Kind).IsEqual(RobotOrderKind.Rearm);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    internal static Vector3[] ThreePointsNear(MatchController match, Vector3 start)
    {
        Vector3 first = OpenGround.Near(match, start + new Vector3(6f, 0f, 0f), 1.5f);
        Vector3 second = OpenGround.Near(match, first + new Vector3(0f, 0f, 6f), 1.5f);
        Vector3 third = OpenGround.Near(match, second + new Vector3(-6f, 0f, 0f), 1.5f);
        return [first, second, third];
    }

    private static Vector3 NearestWoodDeposit(MatchController match)
    {
        Vector3 hq = match.PlayerHq!.GlobalPosition;
        Vector3 best = hq;
        float bestDistance = float.MaxValue;
        foreach (NexusClash.Entities.Deposits.Deposit deposit in match.Deposits)
        {
            if (deposit.ResourceType != RawResourceType.Wood || deposit.IsDepleted)
            {
                continue;
            }

            float distance = deposit.GlobalPosition.DistanceSquaredTo(hq);
            if (distance < bestDistance)
            {
                best = deposit.GlobalPosition;
                bestDistance = distance;
            }
        }

        return best;
    }
}
