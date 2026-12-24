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
        Match match = TestPotters.OnGeneratedMap(MapSeed, TestFactions.Clankers, TestPotters.Potters, RichStart);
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

    /// <summary>The Potters without one role each; the plan still names what is gone.</summary>
    [Theory]
    [InlineData("test_clay_pit")]
    [InlineData("test_reed_bed")]
    [InlineData("test_kiln")]
    [InlineData("test_camp")]
    [InlineData("test_fletchery")]
    public void TheBotSkipsARoleItsFactionLacks(string lacking)
    {
        const float seconds = 90f;
        MatchDefinitions definitions = TestPotters.Definitions();
        FactionRecord potters = definitions.GetFaction(TestPotters.Potters);
        DefinitionId[] left = [.. potters.Buildings.Where(building => building.Value != lacking)];
        Match match = TestPotters.OnGeneratedMap(MapSeed, TestFactions.Clankers, TestPotters.Potters, RichStart,
            definitions.With(factions: [definitions.Factions[0], potters with { Buildings = [.. left] }]));
        MatchBot bot = new(SideId.Orange);
        MatchRunner runner = new(match, [bot], record: false);

        for (int tick = 0; tick < seconds * TickRate.TicksPerSecond; tick++)
        {
            runner.Step();
        }

        Assert.True(bot.IsOpeningComplete, $"The Bot is stuck in its opening without {lacking}.");
        Assert.All(left, building => Assert.Contains(match.Buildings, b => b.Side == SideId.Orange && b.Definition == building));
    }
}
