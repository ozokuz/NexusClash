using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Bot;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Bot;

/// <summary>
/// With several enemy Sides the Bot marches on the nearest one its Robots can walk to, measured
/// along the ground path, and moves on to the next once that Side is Defeated.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class BotEnemyTargetTests
{
    // On ElevationTestMaps.TwoLevelMap Cyan stands low at (-20, -20) and Orange high at (20, -20);
    // the only Ramp is at z ≈ 0, so with it Orange is 40 m away in a line but a ~57 m walk.
    private static readonly Vector3 _limeHq = new(-20f, 0f, 28f);

    [TestCase]
    public async Task TheBotMarchesOnTheEnemyNearestByGroundPathNotByStraightLine()
    {
        await WithFreeForAllThree(withRamp: true, match =>
        {
            Building? target = BotQueries.FindNearestEnemyHq(match, SideId.Cyan);

            AssertThat(target).IsSame(match.GetHq(SideId.Lime));
        });
    }

    [TestCase]
    public async Task TheBotSkipsAnEnemyItsRobotsCannotWalkTo()
    {
        await WithFreeForAllThree(withRamp: false, match =>
        {
            AssertThat(BotQueries.FindNearestEnemyHq(match, SideId.Cyan)).IsSame(match.GetHq(SideId.Lime));
            AssertThat(BotQueries.FindNearestEnemyHq(match, SideId.Lime)).IsSame(match.GetHq(SideId.Cyan));
        });
    }

    [TestCase]
    public async Task OnceItsTargetSideIsDefeatedTheBotMovesOnToTheNextEnemy()
    {
        await WithFreeForAllThree(withRamp: true, match =>
        {
            Building lime = match.GetHq(SideId.Lime)!;
            lime.TakeDamage(lime.CurrentHp + 1);

            AssertThat(match.IsDefeated(SideId.Lime)).IsTrue();
            AssertThat(match.IsDefeated(SideId.Orange)).IsFalse();
            AssertThat(match.HasMatchEnded).IsFalse();
            AssertThat(BotQueries.FindNearestEnemyHq(match, SideId.Cyan)).IsSame(match.GetHq(SideId.Orange));
        });
    }

    [TestCase]
    public async Task OnceItsTargetSideSurrendersTheBotMovesOnToTheNextEnemy()
    {
        await WithFreeForAllThree(withRamp: true, match =>
        {
            match.Surrender(SideId.Lime);

            AssertThat(match.IsDefeated(SideId.Lime)).IsTrue();
            AssertThat(match.HasMatchEnded).IsFalse();
            AssertThat(BotQueries.FindNearestEnemyHq(match, SideId.Cyan)).IsSame(match.GetHq(SideId.Orange));
        });
    }

    private static async Task WithFreeForAllThree(bool withRamp, System.Action<MatchController> check)
    {
        GeneratedMap twoLevels = ElevationTestMaps.TwoLevelMap(withRamp);
        GeneratedMap map = new(
            twoLevels.Settings, twoLevels.Seed, twoLevels.Attempt, twoLevels.Terrain,
            twoLevels.PlayerHq, twoLevels.OrangeHq, twoLevels.Clusters,
            extraHqs: new[] { twoLevels.Terrain.OnGround(_limeHq.ToNumerics()) });
        var config = MatchConfig.LoadDefault();
        config.Format = MatchFormat.FreeForAllThree;
        config.Seats = MatchSeats.Of(SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot);

        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "BotEnemyTarget" });
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, (Node3D)runner.Scene(), config, map);
        try
        {
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            match.SimulationSpeed = 0f;
            check(match);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
}
