using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// The Host draws its Robots from its own <c>MatchView</c>, as a Guest or a Replay of the same Side
/// would: an enemy out of sight stays drawn where it was last seen, whatever the match does with it.
/// </summary>
[TestSuite]
public sealed class HostViewFogTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task AnEnemyOutOfSightStaysDrawnWhereItWasLastSeen()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "HostViewFogScene" });
        Node3D root = new() { Name = "HostViewFogRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;

            // Orange's Bot would order the enemy about once its decision interval falls inside the
            // test's ticks, which depends on how many ticks the frame below ran.
            match.SetBotEnabled(false);
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            Vector3 seenAt = new(10f, 0f, 10f);
            Robot enemy = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, seenAt);
            MatchStaging.PlaceRobot(enemy, seenAt);
            Robot scout = match.SpawnRobot(SideId.Cyan, RobotType.Worker, new Vector3(8f, 0f, 10f));
            MatchStaging.PlaceRobot(scout, new Vector3(8f, 0f, 10f));
            match.RunTicks(1);
            AssertThat(match.LastView!.Sees(enemy.Id)).IsTrue();

            // The scout leaves; the enemy moves on where Cyan cannot see it.
            Vector3 hiddenAt = new(14f, 0f, 14f);
            match.Simulation!.PlaceRobot(scout.Id, new Vector3(-40f, 0f, -40f).ToNumerics(), 0f);
            match.Simulation!.PlaceRobot(enemy.Id, hiddenAt.ToNumerics(), 0f);
            match.RunTicks(1);

            AssertThat(match.LastView!.Sees(enemy.Id)).IsFalse();
            AssertThat(enemy.GlobalPosition.DistanceTo(seenAt)).IsLess(0.01f);

            // Seen again, it is drawn where it stands now.
            match.Simulation!.PlaceRobot(scout.Id, new Vector3(12f, 0f, 14f).ToNumerics(), 0f);
            match.RunTicks(1);

            AssertThat(match.LastView!.Sees(enemy.Id)).IsTrue();
            AssertThat(enemy.GlobalPosition.DistanceTo(hiddenAt)).IsLess(0.01f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
