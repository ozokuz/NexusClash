using NexusClash.Simulation.Robots;
using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Robots;

/// <summary>
/// Robots stand on the ground of a stepped Map and walk up over a Ramp to high ground,
/// even when ordered to a point given at height 0. Uses <see cref="ElevationTestMaps.TwoLevelMap"/>.
/// </summary>
[TestSuite]
public sealed class RobotElevationTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task RobotsClimbTheRampAndStayOnTheGround()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "RobotElevationScene" });
        Node3D root = new() { Name = "RobotElevationRoot" };
        runner.Scene().AddChild(root);

        try
        {
            GeneratedMap map = ElevationTestMaps.TwoLevelMap(withRamp: true);
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, MatchConfig.LoadDefault(), map);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            match.SimulationSpeed = 0f;
            await runner.SimulateFrames(1);

            // The Orange side's opening Robots spawn by their HQ on the high level.
            // Cyan doesn't see them, so the match holds them without nodes.
            List<RobotState> orange = TestRobots.Of(match, SideId.Orange);
            AssertThat(orange.Count).IsGreater(0);
            foreach (RobotState robot in orange)
            {
                AssertThat(robot.Position.Y).IsEqualApprox(map.Terrain.HeightAt(robot.Position), 0.01f);
            }

            Robot walker = match.GetRobots(SideId.Cyan)[0];
            Vector3 goal = new(14f, 0f, 4f);
            MoveOrderResult order = RobotCommandService.IssueMoveOrder(walker, goal);
            AssertThat(order.AcceptedCount).IsEqual(1);
            match.RunTicks(1);

            for (int i = 0; i < 200 && walker.Mover!.IsMoving; i++)
            {
                match.RunTicks(5);
                Vector3 at = walker.GlobalPosition;
                AssertThat(at.Y).OverrideFailureMessage($"Robot at {at} left the ground ({map.Terrain.HeightAt(at.ToNumerics())})")
                    .IsEqualApprox(map.Terrain.HeightAt(at.ToNumerics()), 0.01f);
            }

            Vector3 end = walker.GlobalPosition;
            AssertThat(new Vector2(end.X - goal.X, end.Z - goal.Z).Length()).IsLess(1.5f);
            AssertThat(end.Y).IsEqualApprox(MapTerrain.LevelHeight, 0.01f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
