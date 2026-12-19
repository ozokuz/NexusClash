using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Orders;

/// <summary>
/// Move orders from the command service reach the match, an unreachable one is named, and Robots
/// walk as frames advance. Movement, slots and avoidance are simulation tests (MoveTests,
/// RobotAvoidanceTests).
/// </summary>
[TestSuite]
public sealed class RobotMovementAndOrdersTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task MoveOrdersReachTheMatchAndAnUnreachableOneIsNamed()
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

            // Unreachable target outside the arena must be rejected.
            string? refusal = null;
            arena.MatchController.OrderRefused += reason => refusal = reason;
            RobotCommandService.IssueMoveOrder(first, new Vector3(200f, 0f, 200f));
            OrderOutcome bad = TestTicks.ApplyOrders(arena.MatchController);
            AssertThat(bad.Accepted).IsEqual(0);
            AssertThat(bad.Refused).IsEqual(1);
            AssertThat(refusal).IsEqual("Destination unreachable");
            AssertThat(first.Mover!.IsMoving).IsFalse();

            // Group move for all 4 opening Workers to a walkable point near center.
            MoveOrderResult groupResult = RobotCommandService.IssueMoveOrder(workers, new Vector3(-20f, 0f, -20f), arena.Config.GroupDestinationSpacing);
            AssertThat(groupResult.AllAccepted).IsTrue();
            AssertThat(groupResult.AcceptedCount).IsEqual(4);
            arena.MatchController.RunTicks(1);

            foreach (Robot worker in workers)
            {
                AssertThat(worker.Mover!.IsMoving).IsTrue();
            }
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
