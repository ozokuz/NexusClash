using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// Bots play by a player's Orders: attack waves Attack-move and Rearm by themselves (Auto-rearm),
/// each Bot builds a second HQ once its economy is established, and a Bot never Demolishes.
/// A twenty-minute marathon, in the Soak category: the default suite covers its stages through
/// <see cref="MidGameCombatStageTests"/> and <see cref="BaseExpansionStageTests"/>.
/// </summary>
[Trait("Category", "Soak")]
public sealed class BotDuelTests
{
    private const int Seed = 4242;

    [Fact]
    public void WavesAttackMoveAndRearmByThemselvesAndEachBotBuildsASecondHqAwayFromTheEnemy()
    {
        const int maxSeconds = 20 * 60;
        MatchRunner runner = BotMatches.Create(Seed);
        Match match = runner.Match;
        SideId[] sides = MatchFormats.Sides(MatchFormat.OneVsOne).ToArray();
        Dictionary<EntityId, MatchOrderKind> lastOrderOfRobot = new();
        Dictionary<SideId, int> attackMoves = sides.ToDictionary(side => side, _ => 0);
        HashSet<SideId> rearmedByThemselves = new();
        Dictionary<SideId, BuildingState> secondHqs = new();
        int demolishes = 0;

        for (int tick = 0; tick < maxSeconds * TickRate.TicksPerSecond && !match.Outcome.IsOver
            && (rearmedByThemselves.Count == 0 || secondHqs.Count < sides.Length); tick++)
        {
            foreach (AppliedOrder applied in runner.Step().Applied)
            {
                MatchOrder order = applied.Order;
                demolishes += order.Kind == MatchOrderKind.Demolish ? 1 : 0;
                if (order.Kind == MatchOrderKind.AttackMove && applied.Phase == MatchOrderPhase.Bots)
                {
                    attackMoves[order.Side]++;
                }

                if (order.Kind != MatchOrderKind.SetAutoRearm)
                {
                    foreach (EntityId robot in order.Robots)
                    {
                        lastOrderOfRobot[robot] = order.Kind;
                    }
                }
            }

            foreach (RobotState robot in match.Robots)
            {
                if (robot is { IsAlive: true, Combat.Order: CombatOrder.Rearming }
                    && lastOrderOfRobot.TryGetValue(robot.Id, out MatchOrderKind last) && last == MatchOrderKind.AttackMove)
                {
                    rearmedByThemselves.Add(robot.Side);
                }
            }

            foreach (BuildingState hq in match.Buildings)
            {
                if (hq is { IsAlive: true, IsUnderConstruction: false } && hq.Definition == TestMatches.Hq && hq.Id != match.StartingHqOf(hq.Side))
                {
                    secondHqs.TryAdd(hq.Side, hq);
                }
            }
        }

        foreach (SideId side in sides)
        {
            Assert.True(attackMoves[side] > 0, $"{side}'s Bot gave no Attack-move.");
            Assert.True(secondHqs.TryGetValue(side, out BuildingState? second), $"{side}'s Bot built no second HQ.");
            Vector3 first = match.GetBuilding(match.StartingHqOf(side)).Position;
            foreach (SideId enemy in MatchFormats.EnemiesOf(MatchFormat.OneVsOne, side))
            {
                Vector3 enemyHq = match.Map!.GetHqPosition(enemy);
                Assert.True(Horizontal(second!.Position, enemyHq) >= Horizontal(first, enemyHq), $"{side}'s second HQ stands closer to the enemy than its first.");
            }
        }

        Assert.NotEmpty(rearmedByThemselves);
        Assert.Equal(0, demolishes);
    }

    private static float Horizontal(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
}
