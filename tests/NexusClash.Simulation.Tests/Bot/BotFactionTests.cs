using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// The Bot plays a Faction it was not written for (<see cref="TestPotters"/>): it finds its Stations,
/// factories and Robots by what they do and follows the plan authored on the Faction.
/// </summary>
public sealed class BotFactionTests
{
    private const int MapSeed = 4242;

    /// <summary>Goods enough to play the opening without waiting for them, so an attack comes sooner.</summary>
    private const float RichStart = 6f;
    private const float MaxSeconds = 300f;

    [Fact]
    public void TheBotOpensMakesFightersAndAttacksWithAFactionOfOtherContent()
    {
        MatchBot bot = new(SideId.Orange);
        var match = TestPotters.OnGeneratedMap(MapSeed, TestFactions.Clankers, TestPotters.Potters, RichStart);
        MatchRunner runner = new(match, [bot], record: false);
        List<MatchOrder> orders = [];
        HashSet<DefinitionId> gathered = [];
        HashSet<EntityId> openingRobots = [.. match.Robots.Select(robot => robot.Id)];
        HashSet<DefinitionId> built = [];

        for (int tick = 0; tick < MaxSeconds * TickRate.TicksPerSecond && bot.LaunchCount == 0; tick++)
        {
            orders.AddRange(runner.Step().Applied.Select(applied => applied.Order));
            foreach (RobotState robot in match.Robots.Where(robot => robot.Side == SideId.Orange))
            {
                if (robot.Gathering is { HasCargo: true, CargoType: DefinitionId good })
                {
                    gathered.Add(good);
                }

                if (!openingRobots.Contains(robot.Id))
                {
                    built.Add(robot.Definition);
                }
            }
        }

        Assert.True(bot.IsOpeningComplete, $"The Bot did not finish its opening within {MaxSeconds} s.");
        foreach (DefinitionId building in new[] { TestPotters.ClayPit, TestPotters.ReedBed, TestPotters.Kiln, TestPotters.Camp, TestPotters.Fletchery })
        {
            Assert.Contains(match.Buildings, b => b.Side == SideId.Orange && b.IsOperational && b.Definition == building);
        }

        Assert.Equal([TestPotters.Clay, TestPotters.Reeds], gathered.OrderBy(good => good.Value));
        Assert.Contains(TestPotters.Bowman, built);
        Assert.True(bot.LaunchCount > 0, $"The Bot launched no attack within {MaxSeconds} s.");
        Assert.NotEmpty(bot.AttackGroup);
        Assert.All(bot.AttackGroup, id => Assert.Equal(TestPotters.Bowman, match.GetRobot(id).Definition));
        Assert.All(orders.Where(order => order.Kind == MatchOrderKind.Build).SelectMany(order => order.Robots),
            id => Assert.Equal(TestPotters.Mason, match.GetRobot(id).Definition));
    }
}
