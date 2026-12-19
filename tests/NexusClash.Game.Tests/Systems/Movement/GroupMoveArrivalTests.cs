using NexusClash.Simulation;
using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Movement;

/// <summary>
/// On a generated map, every Robot of a group move gets to its spot and stops: none is left
/// pressing forever against Robots that arrived first, around the HQ or across the map.
/// </summary>
[TestSuite]
public sealed class GroupMoveArrivalTests
{
    private const int SettleSeconds = 30;

    [TestCase]
    [RequireGodotRuntime]
    public async Task EveryRobotOfAGroupMoveArrivesAndStops()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "GroupMoveScene" });
        Node3D root = new() { Name = "GroupMoveRoot" };
        runner.Scene().AddChild(root);
        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, MatchConfig.LoadDefault());
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);
            Vector3 cyanHq = match.GetHq(SideId.Cyan)!.GlobalPosition;
            Vector3 orangeHq = match.GetHq(SideId.Orange)!.GlobalPosition;

            // Past the HQ, from its west side to its east side.
            List<Robot> aroundHq = new();
            for (int i = 0; i < 6; i++)
            {
                aroundHq.Add(Spawn(match, cyanHq + new Vector3(-6f, 0f, -1.5f + i * 0.9f)));
            }

            RobotCommandService.IssueMoveOrder(aroundHq, OpenGround.Near(match, cyanHq + new Vector3(7f, 0f, 0f), 0.6f));
            match.RunTicks(TickRate.TicksPerSecond * SettleSeconds);
            AssertAllStopped(aroundHq, "around the HQ");

            // A bigger group across the map, the opening Workers included.
            List<Robot> acrossMap = new(match.GetRobots(SideId.Cyan));
            for (int i = 0; i < 10; i++)
            {
                acrossMap.Add(Spawn(match, cyanHq + new Vector3(4f + (i % 5) * 1.2f, 0f, 4f + (i / 5) * 1.2f)));
            }

            RobotCommandService.IssueMoveOrder(acrossMap, cyanHq.Lerp(orangeHq, 0.75f));
            match.RunTicks(TickRate.TicksPerSecond * SettleSeconds * 2);
            AssertAllStopped(acrossMap, "across the map");
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static Robot Spawn(MatchController match, Vector3 near)
    {
        return match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, OpenGround.Near(match, near, 0.6f));
    }

    private static void AssertAllStopped(List<Robot> group, string move)
    {
        foreach (Robot robot in group)
        {
            Vector3 at = robot.GlobalPosition;
            Vector3 to = robot.Mover!.CurrentDestination;
            AssertThat(robot.Mover.IsMoving)
                .OverrideFailureMessage($"Robot {robot.Id.Value} is still moving {move}: at {at}, {new Vector2(to.X - at.X, to.Z - at.Z).Length():0.00} m from its spot {to}")
                .IsFalse();
        }
    }
}
