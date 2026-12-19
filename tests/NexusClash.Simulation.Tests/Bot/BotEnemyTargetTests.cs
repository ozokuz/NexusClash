using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// With several enemy Sides a Bot's attack wave marches on the nearest enemy HQ its Robots can walk
/// to, measured along the ground path, and moves on to the next once that Side is Defeated.
/// </summary>
public sealed class BotEnemyTargetTests
{
    // On the two-level Map Cyan stands low at (-20, -20) and Orange high at (20, -20); the only
    // Ramp is at z ≈ 0, so with it Orange is 40 m away in a line but a ~57 m walk. Lime stands low
    // at (-20, 28), 48 m away either way.
    private static readonly Vector3 _limeHq = new(-20f, 0f, 28f);
    private const float MaxSecondsToLaunch = 10f;

    [Fact]
    public void TheWaveMarchesOnTheEnemyNearestByGroundPathNotByStraightLine()
    {
        MatchRunner runner = FreeForAllThree(withRamp: true, SideId.Cyan);

        Assert.Equal(HqOf(runner.Match, SideId.Lime), WaveTarget(runner, SideId.Cyan));
    }

    [Fact]
    public void TheWaveSkipsAnEnemyItsRobotsCannotWalkTo()
    {
        MatchRunner cyan = FreeForAllThree(withRamp: false, SideId.Cyan);
        MatchRunner lime = FreeForAllThree(withRamp: false, SideId.Lime);

        Assert.Equal(HqOf(cyan.Match, SideId.Lime), WaveTarget(cyan, SideId.Cyan));
        Assert.Equal(HqOf(lime.Match, SideId.Cyan), WaveTarget(lime, SideId.Lime));
    }

    [Fact]
    public void OnceItsTargetSideIsDefeatedTheWaveMovesOnToTheNextEnemy()
    {
        MatchRunner runner = FreeForAllThree(withRamp: true, SideId.Cyan);
        Match match = runner.Match;
        // Orange, which has no Bot here, destroys Lime's HQ.
        TestDamage.Destroy(match, match.StartingHqOf(SideId.Lime), by: SideId.Orange);

        Assert.True(match.IsDefeated(SideId.Lime));
        Assert.False(match.IsDefeated(SideId.Orange));
        Assert.False(match.Outcome.IsOver);
        Assert.Equal(HqOf(match, SideId.Orange), WaveTarget(runner, SideId.Cyan));
    }

    [Fact]
    public void OnceItsTargetSideSurrendersTheWaveMovesOnToTheNextEnemy()
    {
        MatchRunner runner = FreeForAllThree(withRamp: true, SideId.Cyan);
        runner.Step([new SubmittedOrder(SideId.Lime, MatchOrder.Surrender(SideId.Lime))]);

        Assert.True(runner.Match.IsDefeated(SideId.Lime));
        Assert.False(runner.Match.Outcome.IsOver);
        Assert.Equal(HqOf(runner.Match, SideId.Orange), WaveTarget(runner, SideId.Cyan));
    }

    /// <summary>
    /// A three-Side free-for-all on the two-level Map with a Bot for <paramref name="botSide"/> only,
    /// which holds a Reserve and a full attack wave of loaded Combat robots beside its HQ.
    /// </summary>
    private static MatchRunner FreeForAllThree(bool withRamp, SideId botSide)
    {
        GeneratedMap map = TestElevationMaps.TwoLevelMap(withRamp, extraHqs: [_limeHq]);
        MatchStartSettings settings = new(MatchFormat.FreeForAllThree, 1)
        {
            Map = map,
            SidesKnowingEnemyHqs = MatchFormats.Sides(MatchFormat.FreeForAllThree),
        };
        Match match = new(settings, TestDamage.WithAttackers(ShippedDefinitions.Create()), new DotRecastPathfinder(map.Terrain));
        Vector3 hq = match.GetBuilding(match.StartingHqOf(botSide)).Position;
        var inward = Vector3.Normalize(new Vector3(-hq.X, 0f, -hq.Z));
        for (int i = 0; i < 6; i++)
        {
            Vector3 offset = (inward * (5f + (i / 3 * 1.5f))) + (new Vector3(inward.Z, 0f, -inward.X) * ((i % 3) - 1) * 1.5f);
            EntityId robot = match.SpawnRobot(botSide, TestMatches.CombatRobot, match.Map!.Terrain.OnGround(hq + offset));
            match.SetAmmo(robot, match.GetRobot(robot).Combat!.MagazineCapacity);
        }

        return new MatchRunner(match, [new MatchBot(botSide)]);
    }

    private static EntityId HqOf(Match match, SideId side) => match.StartingHqOf(side);

    /// <summary>Runs the match until <paramref name="side"/>'s Bot sends a wave by Attack-move, and returns the enemy HQ the wave heads for.</summary>
    private static EntityId WaveTarget(MatchRunner runner, SideId side)
    {
        int ticks = (int)(MaxSecondsToLaunch * TickRate.TicksPerSecond);
        for (int i = 0; i < ticks; i++)
        {
            foreach (AppliedOrder applied in runner.Step().Applied)
            {
                if (applied.Order.Side == side && applied.Order.Kind == MatchOrderKind.AttackMove)
                {
                    return HqAt(runner.Match, applied.Order.Point);
                }
            }
        }

        Assert.Fail($"{side}'s Bot sent no wave within {MaxSecondsToLaunch} s.");
        return EntityId.None;
    }

    private static EntityId HqAt(Match match, Vector3 point)
    {
        foreach (BuildingState building in match.Buildings)
        {
            if (building.Definition == TestMatches.Hq && Vector3.Distance(building.Position, point) < 0.5f)
            {
                return building.Id;
            }
        }

        Assert.Fail($"The wave heads for {point}, where no HQ stands.");
        return EntityId.None;
    }
}
