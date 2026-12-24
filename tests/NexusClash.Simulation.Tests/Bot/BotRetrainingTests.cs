using System.Collections.Generic;
using System.Linq;
using System.Numerics;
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

    [Fact]
    public void ABotWithOnlyFightersAtItsUnitCapRetrainsOneBack()
    {
        Match match = TestRetraining.OnFlatGround(out _);
        match.AddBuilding(SideId.Cyan, TestRetraining.Elder, new Vector3(-14f, 0f, 0f));
        SpawnPikemen(match, 12);

        List<MatchOrder> orders = RunBot(match, 20f);

        Assert.Single(orders, order => order.Kind == MatchOrderKind.Retrain);
        Assert.Single(match.Units, unit => unit.Side == SideId.Cyan && unit.Definition == TestRetraining.Villager);
    }

    [Theory]
    [InlineData(true, 11)]
    [InlineData(false, 11)]
    [InlineData(false, 3)]
    public void ABotKeepsItsFightersWhileItHasAWorkerOrCanGetOne(bool hasWorker, int fighters)
    {
        MatchDefinitions definitions = TestRetraining.With(TestMatches.Definitions());
        if (!hasWorker)
        {
            // Its HQ brings Villagers, and there is room for one.
            definitions = definitions.With(buildings:
            [
                .. definitions.Buildings.Select(building => building.Id == TestRetraining.Elder
                    ? building with { Housing = 12, Arrivals = new ArrivalRecord(TestRetraining.Villager, 60f) }
                    : building),
            ]);
        }

        Match match = TestRetraining.OnFlatGround(out _, definitions: definitions);
        match.AddBuilding(SideId.Cyan, TestRetraining.Elder, new Vector3(-14f, 0f, 0f));
        SpawnPikemen(match, fighters);
        if (hasWorker)
        {
            match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(-8f, 0f, 8f));
        }

        Assert.DoesNotContain(RunBot(match, 10f), order => order.Kind == MatchOrderKind.Retrain);
    }

    private static void SpawnPikemen(Match match, int count)
    {
        for (int i = 0; i < count; i++)
        {
            match.SpawnUnit(SideId.Cyan, TestRetraining.Pikeman, new Vector3(-8f + (i % 4), 0f, 6f + (i / 4)));
        }
    }

    private static List<MatchOrder> RunBot(Match match, float seconds)
    {
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(18f, 0f, 18f));
        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);
        List<MatchOrder> orders = [];
        for (int tick = 0; tick < seconds * TickRate.TicksPerSecond; tick++)
        {
            orders.AddRange(runner.Step().Applied.Select(applied => applied.Order));
        }

        return orders;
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
