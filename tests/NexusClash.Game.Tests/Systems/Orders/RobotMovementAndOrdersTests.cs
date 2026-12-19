using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Orders;

[TestSuite]
public sealed class RobotMovementAndOrdersTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void AvoidancePriorityMapsUnityLowerIsHigherToGodotHigherIsHigher()
    {
        float moving = MoveToTarget.MapUnityAvoidancePriority(MoveToTarget.DefaultMovingPriority);
        float idle = MoveToTarget.MapUnityAvoidancePriority(MoveToTarget.DefaultIdlePriority);

        AssertThat(moving).IsEqualApprox(0.60f, 0.001f);
        AssertThat(idle).IsEqualApprox(0.40f, 0.001f);
        AssertThat(moving).IsGreater(idle);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task MatchInitializeSpawnsOpeningWorkersWithAvoidanceAndIdlePriority()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "OpeningRosterRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            arena.MatchController.InitializeMatch();

            IReadOnlyList<Robot> playerWorkers = arena.MatchController.GetRobots(SideId.Cyan);
            IReadOnlyList<Robot> orangeWorkers = arena.MatchController.GetRobots(SideId.Orange);

            AssertThat(playerWorkers.Count).IsEqual(4);
            AssertThat(orangeWorkers.Count).IsEqual(4);

            float expectedIdlePriority = MoveToTarget.MapUnityAvoidancePriority(arena.Config.IdleAvoidancePriority);
            for (int i = 0; i < playerWorkers.Count; i++)
            {
                Robot r = playerWorkers[i];
                AssertThat(r.Side).IsEqual(SideId.Cyan);
                AssertThat(r.Type).IsEqual(RobotType.Worker);
                AssertThat(r.Mover!.Agent).IsNotNull();
                AssertThat(r.Mover.Agent!.AvoidanceEnabled).IsFalse();
                AssertThat(r.Mover.AvoidancePriority).IsEqualApprox(expectedIdlePriority, 0.001f);
            }
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task SingleAndGroupMoveOrdersValidateReachabilityAndAssignDistinctSlots()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "OrdersRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            arena.MatchController.InitializeMatch();
            await runner.SimulateFrames(1);

            IReadOnlyList<Robot> workers = arena.MatchController.GetRobots(SideId.Cyan);
            Robot first = workers[0];
            float expectedMoving = MoveToTarget.MapUnityAvoidancePriority(arena.Config.MovingAvoidancePriority);
            float expectedIdle = MoveToTarget.MapUnityAvoidancePriority(arena.Config.IdleAvoidancePriority);

            // Unreachable target outside the arena must be rejected.
            MoveOrderResult badResult = RobotCommandService.IssueMoveOrder(first, new Vector3(200f, 0f, 200f));
            AssertThat(badResult.AcceptedCount).IsEqual(0);
            AssertThat(badResult.RejectedCount).IsEqual(1);
            AssertThat(badResult.FailureReason).IsEqual("Destination unreachable");
            AssertThat(first.Mover!.IsMoving).IsFalse();
            AssertThat(first.Mover.AvoidancePriority).IsEqualApprox(expectedIdle, 0.001f);

            // Group move for all 4 opening Workers to a walkable point near center.
            MoveOrderResult groupResult = RobotCommandService.IssueMoveOrder(workers, new Vector3(-20f, 0f, -20f), arena.Config.GroupDestinationSpacing);
            AssertThat(groupResult.AllAccepted).IsTrue();
            AssertThat(groupResult.AcceptedCount).IsEqual(4);
            AssertThat(groupResult.AssignedDestinations.Count).IsEqual(4);

            // Every robot must have moving priority and pairwise distinct slots.
            for (int i = 0; i < workers.Count; i++)
            {
                AssertThat(workers[i].Mover!.IsMoving).IsTrue();
                AssertThat(workers[i].Mover!.AvoidancePriority).IsEqualApprox(expectedMoving, 0.001f);
                for (int j = i + 1; j < groupResult.AssignedDestinations.Count; j++)
                {
                    Vector3 delta = groupResult.AssignedDestinations[i] - groupResult.AssignedDestinations[j];
                    delta.Y = 0f;
                    AssertThat(delta.Length()).IsGreaterEqual(0.84f);
                }
            }

            // Stopping a robot returns it to idle priority.
            first.Mover.Stop();
            AssertThat(first.Mover!.IsMoving).IsFalse();
            AssertThat(first.Mover.AvoidancePriority).IsEqualApprox(expectedIdle, 0.001f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task RobotMovesAlongNavMeshWhenFramesAdvance()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "MoveStepRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            arena.MatchController.InitializeMatch();
            await runner.SimulateFrames(1);

            Robot worker = arena.MatchController.GetRobots(SideId.Cyan)[0];
            Vector3 startPos = worker.GlobalPosition;
            Vector3 targetPos = new(-22f, 0f, -22f);

            MoveOrderResult res = RobotCommandService.IssueMoveOrder(worker, targetPos);
            AssertThat(res.AllAccepted).IsTrue();

            await runner.SimulateFrames(20);

            Vector3 movedPos = worker.GlobalPosition;
            float movedDistance = new Vector2(movedPos.X - startPos.X, movedPos.Z - startPos.Z).Length();
            AssertThat(movedDistance).IsGreater(0.25f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
