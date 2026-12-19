using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Bot;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Bot;

/// <summary>
/// A 2v2 match with a Bot in every Seat runs: each Bot builds up its own Side and fights the other
/// Team, and no Robot or Turret ever targets an ally.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class TwoVsTwoBotMatchTests
{
    private const float StepSeconds = 0.25f;
    private const float MatchSeconds = 480f;

    [TestCase]
    public async Task ATwoVsTwoBotMatchRunsAndAlliesNeverTargetEachOther()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TwoVsTwoBotMatch" });
        var config = MatchConfig.LoadDefault();
        config.Format = MatchFormat.TwoVsTwo;
        config.Seats = MatchSeats.Of(SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot);
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, (Node3D)runner.Scene(), config);
        try
        {
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            List<BotController> bots = new();
            foreach (SideId side in match.Sides)
            {
                BotController bot = match.BotFor(side)!;
                bot.SetProcess(false); // Driven deterministically by StepSimulation.
                bots.Add(bot);
            }

            int steps = Mathf.CeilToInt(MatchSeconds / StepSeconds);
            for (int step = 0; step < steps && !match.HasMatchEnded; step++)
            {
                BotTestHarness.StepSimulation(match, bots, StepSeconds);
                AssertNoAllyIsTargeted(match);
            }

            int launches = 0;
            foreach (SideId side in match.Sides)
            {
                // A Defeated Side has nothing left; every other Side has built.
                if (!match.IsDefeated(side))
                {
                    AssertThat(match.GetSide(side).Buildings.Count).IsGreater(1);
                }

                launches += match.BotFor(side)!.LaunchCount;
            }

            AssertThat(launches).IsGreater(0);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    private static void AssertNoAllyIsTargeted(MatchController match)
    {
        foreach (SideId side in match.Sides)
        {
            foreach (Robot robot in match.GetRobots(side))
            {
                if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive)
                {
                    continue;
                }

                AssertNotAllied(match, robot, robot.Combat?.ExplicitTarget);
                AssertNotAllied(match, robot, robot.Combat?.ResumeAttackTarget);
                AssertNotAllied(match, robot, robot.Worker?.AttackTarget);
            }

            foreach (Building building in match.GetBuildings(side))
            {
                if (building != null && GodotObject.IsInstanceValid(building) && building.Type == BuildingType.Turret)
                {
                    AssertNotAllied(match, building, building.Turret?.CurrentTarget);
                }
            }
        }
    }

    private static void AssertNotAllied(MatchController match, SideEntity attacker, SideEntity? target)
    {
        if (target == null || !GodotObject.IsInstanceValid(target))
        {
            return;
        }

        AssertThat(match.AreAllies(attacker.Side, target.Side))
            .OverrideFailureMessage($"{attacker.Name} ({attacker.Side}) targets ally {target.Name} ({target.Side})")
            .IsFalse();
    }
}
