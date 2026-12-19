using NexusClash.Simulation;
using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Tests.Systems.Bot;

/// <summary>
/// In a Bot-vs-Bot match each Bot plays by a player's Orders: its attack waves Attack-move and
/// Rearm by themselves (Auto-rearm), it builds a second HQ once its economy is established, and it
/// never Demolishes.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class BotDuelOrdersTests
{
    private const int TicksPerFrame = TickRate.TicksPerSecond * 2;
    private const float MaxMatchMinutes = 20f;

    [TestCase]
    public async Task BotWavesAttackMoveRearmByThemselvesAndEachBotBuildsASecondHq()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "BotDuelOrders" });
        var config = MatchConfig.LoadDefault();
        config.Seats = MatchSeats.BotVsBot;
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, (Node3D)runner.Scene(), config);
        try
        {
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            match.SimulationSpeed = 0f; // Driven by RunTicks below.

            Dictionary<EntityId, MatchOrderKind> lastOrderOfRobot = new();
            Dictionary<SideId, int> botAttackMoves = new();
            HashSet<SideId> rearmedByThemselves = new();
            HashSet<SideId> builtSecondHq = new();
            Dictionary<SideId, Building> startingHqs = new();
            Dictionary<SideId, Building> secondHqs = new();
            int demolishes = 0;
            foreach (SideId side in match.Sides)
            {
                botAttackMoves[side] = 0;
                startingHqs[side] = match.GetHq(side)!;
            }

            match.OrderRecorded += recorded =>
            {
                MatchOrder order = recorded.Order;
                if (order.Kind == MatchOrderKind.Demolish)
                {
                    demolishes++;
                }

                if (order.Kind == MatchOrderKind.AttackMove && recorded.Phase == MatchOrderPhase.Bots)
                {
                    botAttackMoves[order.Side]++;
                }

                if (order.Kind != MatchOrderKind.SetAutoRearm)
                {
                    foreach (EntityId robot in order.Robots)
                    {
                        lastOrderOfRobot[robot] = order.Kind;
                    }
                }
            };

            int maxTicks = Mathf.CeilToInt(MaxMatchMinutes * 60f * TickRate.TicksPerSecond);
            while (!match.HasMatchEnded && match.CurrentTick < maxTicks
                && (rearmedByThemselves.Count == 0 || builtSecondHq.Count < match.Sides.Count))
            {
                match.RunTicks(TicksPerFrame);
                foreach (SideId side in match.Sides)
                {
                    foreach (Robot robot in match.GetRobots(side))
                    {
                        if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive || robot.Combat == null)
                        {
                            continue;
                        }

                        if (robot.Combat.State == CombatRobotState.Rearming
                            && lastOrderOfRobot.TryGetValue(robot.Id, out MatchOrderKind last)
                            && last == MatchOrderKind.AttackMove)
                        {
                            rearmedByThemselves.Add(side);
                        }
                    }

                    foreach (Building hq in match.GetFinishedHqs(side))
                    {
                        if (hq != startingHqs[side])
                        {
                            builtSecondHq.Add(side);
                            secondHqs[side] = hq;
                        }
                    }
                }

                await runner.SimulateFrames(1);
            }

            GD.Print($"Bot duel: {match.ElapsedSeconds / 60f:0.0} simulated minutes; attack-moves {string.Join(", ", botAttackMoves)}; "
                + $"rearmed by themselves {string.Join(", ", rearmedByThemselves)}; second HQ {string.Join(", ", builtSecondHq)}");

            foreach (SideId side in match.Sides)
            {
                AssertThat(botAttackMoves[side])
                    .OverrideFailureMessage($"{side}'s Bot gave no Attack-move")
                    .IsGreater(0);
                AssertThat(builtSecondHq.Contains(side))
                    .OverrideFailureMessage($"{side}'s Bot built no second HQ")
                    .IsTrue();
                AssertThat(secondHqs.TryGetValue(side, out Building? second) && SecondHqIsNoCloserToTheEnemy(match, side, startingHqs[side], second))
                    .OverrideFailureMessage($"{side}'s second HQ stands closer to the enemy than its first")
                    .IsTrue();
            }

            AssertThat(rearmedByThemselves.Count)
                .OverrideFailureMessage("No Attack-moving Combat robot went to Rearm by itself")
                .IsGreater(0);
            AssertThat(demolishes).IsEqual(0);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    private static bool SecondHqIsNoCloserToTheEnemy(MatchController match, SideId side, Building first, Building second)
    {
        foreach (SideId other in match.Sides)
        {
            if (other == side)
            {
                continue;
            }

            Building? enemyHq = match.GetHq(other);
            if (enemyHq == null || !GodotObject.IsInstanceValid(enemyHq))
            {
                continue;
            }

            Vector3 enemy = enemyHq.GlobalPosition;
            if (Flat(second.GlobalPosition - enemy) < Flat(first.GlobalPosition - enemy))
            {
                return false;
            }
        }

        return true;
    }

    private static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length();
}
