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
/// A 2v2 match with a Bot in every Seat runs: each Bot builds up its own Side and fights the other
/// Team, and no shot or blow ever hits an ally.
/// An eight-minute marathon, in the Soak category: the default suite covers its stages through
/// <see cref="MidGameCombatStageTests"/> and <see cref="EarlyEconomyStageTests"/>.
/// </summary>
[Trait("Category", "Soak")]
public sealed class TwoVsTwoBotMatchTests
{
    [Fact]
    public void ATwoVsTwoBotMatchRunsAndNoShotOrBlowEverHitsAnAlly()
    {
        const int matchSeconds = 480;
        MatchRunner runner = BotMatches.Create(12, MatchFormat.TwoVsTwo);
        Match match = runner.Match;
        Dictionary<EntityId, SideId> sideOf = new();
        for (int tick = 0; tick < matchSeconds * TickRate.TicksPerSecond && !match.Outcome.IsOver; tick++)
        {
            foreach (RobotState robot in match.Robots)
            {
                sideOf[robot.Id] = robot.Side;
            }

            foreach (BuildingState building in match.Buildings)
            {
                sideOf[building.Id] = building.Side;
            }

            foreach (TickEvent tickEvent in runner.Step().Events)
            {
                (EntityId attacker, EntityId target) = tickEvent switch
                {
                    ShotFired shot => (shot.Shooter, shot.Target),
                    EntityDamaged damaged => (damaged.Source, damaged.Target),
                    _ => (EntityId.None, EntityId.None),
                };
                if (sideOf.TryGetValue(attacker, out SideId attackerSide) && sideOf.TryGetValue(target, out SideId targetSide))
                {
                    Assert.False(
                        MatchFormats.TeamOf(MatchFormat.TwoVsTwo, attackerSide) == MatchFormats.TeamOf(MatchFormat.TwoVsTwo, targetSide),
                        $"{attackerSide}'s {attacker} hit ally {targetSide}'s {target} at tick {tickEvent.Tick}.");
                }
            }
        }

        foreach (SideId side in MatchFormats.Sides(MatchFormat.TwoVsTwo))
        {
            // A Defeated Side has nothing left; every other Side has built.
            if (!match.IsDefeated(side))
            {
                Assert.True(match.Buildings.Count(b => b.Side == side && b.IsAlive) > 1, $"{side}'s Bot built nothing.");
            }
        }

        Assert.True(runner.Sources.OfType<MatchBot>().Sum(bot => bot.LaunchCount) > 0);
    }
}
