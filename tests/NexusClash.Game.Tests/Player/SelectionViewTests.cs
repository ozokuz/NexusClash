using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The selection follows the local viewer's match view: what leaves sight drops out, and a restore keeps what the view still holds.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SelectionViewTests
{
    [TestCase]
    public async Task AnEnemyLeavingSightDropsOutAndOwnRobotsSurviveARestore()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "SelectionViewScene" });
        Node3D root = new() { Name = "SelectionViewRoot" };
        runner.Scene().AddChild(root);
        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            SelectionManager selection = new();

            Robot worker = match.GetRobots(SideId.Cyan)[0];
            EntityId enemyId = TestRobots.Of(match, SideId.Orange)[0].Id;
            Vector3 enemyHome = TestRobots.PositionOf(match, enemyId);
            MatchStaging.WalkRobot(match, enemyId, OpenGround.Near(match, worker.GlobalPosition + new Vector3(-3f, 0f, 0f), 1f));
            match.RunTicks(1);
            AssertThat(match.TryGetRobot(enemyId, out Robot? seenEnemy)).IsTrue();
            Robot enemy = seenEnemy!;
            AssertThat(match.LastView!.TryGetRobot(enemy.Id, out _)).IsTrue();
            AssertThat(match.LastView.TryGetRobot(enemy.Id, out RobotView? seen) && seen.Detail == null).IsTrue();

            selection.ReplaceWithRobots([worker, enemy]);
            selection.PruneMissing(match.LastView);
            AssertThat(selection.SelectedRobots.Count).IsEqual(2);

            SimulationKeyframe keyframe = match.CaptureKeyframe();
            MatchStaging.WalkRobot(match, enemyId, enemyHome);
            match.RunTicks(1);
            selection.PruneMissing(match.LastView!);
            AssertThat(selection.SelectedRobots).ContainsExactly(worker);

            match.RunTicks(3);
            match.RestoreKeyframe(keyframe);
            selection.PruneMissing(match.LastView!);
            AssertThat(selection.SelectedRobots).ContainsExactly(worker);
            AssertThat(match.LastView!.Epoch).IsEqual(match.Simulation!.ViewEpoch);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
