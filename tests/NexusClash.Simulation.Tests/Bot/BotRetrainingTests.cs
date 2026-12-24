using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>The Bot plays a Faction whose only fighters are Retrained Workers (<see cref="TestRetraining"/>).</summary>
public sealed class BotRetrainingTests
{
    private const float MaxSeconds = 240f;

    /// <summary>The fewest gatherers the shipped tuning wants, during the opening and after it.</summary>
    private const int NeededWorkers = 4;

    [Fact]
    public void TheBotAttacksWithRetrainedFightersAndKeepsTheWorkersItNeeds()
    {
        Match match = TestRetraining.OnGeneratedMap(startingResourcesMultiplier: 6f, definitions: WithOpeningVillagers(12));
        HashSet<EntityId> opening = [.. match.Units.Where(unit => unit.Side == SideId.Cyan).Select(unit => unit.Id)];
        MatchBot bot = new(SideId.Cyan);
        MatchRunner runner = new(match, [bot], record: false);

        int fewestWorkers = int.MaxValue;
        for (int tick = 0; tick < MaxSeconds * TickRate.TicksPerSecond && bot.LaunchCount == 0; tick++)
        {
            runner.Step();
            fewestWorkers = System.Math.Min(fewestWorkers, match.Units.Count(IsStayingVillager));
        }

        Assert.True(bot.LaunchCount > 0, $"The Bot launched no attack within {MaxSeconds} s.");
        Assert.NotEmpty(bot.AttackGroup);
        Assert.All(bot.AttackGroup, id =>
        {
            Assert.Contains(id, opening);
            Assert.Contains(match.GetUnit(id).Definition, new[] { TestRetraining.Pikeman, TestRetraining.Slinger });
        });
        Assert.True(fewestWorkers >= NeededWorkers, $"The Bot was left with {fewestWorkers} Workers.");
    }

    [Fact]
    public void TheBotRetrainsNobodyWhileItNeedsEveryWorker()
    {
        const float seconds = 60f;
        Match match = TestRetraining.OnGeneratedMap(startingResourcesMultiplier: 6f);
        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);
        List<MatchOrder> orders = [];

        for (int tick = 0; tick < seconds * TickRate.TicksPerSecond; tick++)
        {
            orders.AddRange(runner.Step().Applied.Select(applied => applied.Order));
        }

        Assert.Contains(match.Buildings, b => b.Side == SideId.Cyan && b.IsOperational && b.Definition == TestRetraining.Yard);
        Assert.DoesNotContain(orders, order => order.Kind == MatchOrderKind.Retrain);
    }

    private static bool IsStayingVillager(UnitState unit) =>
        unit.Side == SideId.Cyan && unit.Definition == TestRetraining.Villager && unit.Retraining == null;

    private static MatchDefinitions WithOpeningVillagers(int count)
    {
        MatchDefinitions definitions = TestRetraining.With(ShippedDefinitions.Create());
        return definitions.With(factions:
        [
            .. definitions.Factions.Select(faction => faction.Id == TestRetraining.Village
                ? faction with { OpeningUnits = [new OpeningUnits(TestRetraining.Villager, count)] }
                : faction),
        ]);
    }
}
