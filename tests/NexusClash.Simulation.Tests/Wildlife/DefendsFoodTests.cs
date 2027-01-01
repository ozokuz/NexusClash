using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Wildlife;

/// <summary>Animals that live at a Deposit, eat from it and attack whoever works there.</summary>
public sealed class DefendsFoodTests
{
    private static readonly DefinitionId _berries = new("berries");
    private static readonly DefinitionId _meat = new("meat");
    private static readonly WildlifeRecord _boars = new()
    {
        Unit = TestWildlife.Strong.Id,
        Habit = new DefendsFood { Foods = [_berries], Radius = 5f, Reach = 9f, EatSeconds = 2f, LeavesShare = 0.9f, Smells = 12f },
        Count = 3,
        Leaves = [new GoodAmount(_meat, 6)],
        LeavesSeconds = 60f,
        BreedsFrom = 2,
        Young = 3,
        Most = 5,
    };

    [Fact]
    public void WhoeverWorksAtTheirFoodIsAttackedAndNotFollowedFar()
    {
        Match match = Begin(out DepositState food);
        EntityId passer = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), food.Position + new Vector3(4f, 0f, 0f));
        TestMatches.RunTicks(match, 100);
        Assert.Equal(match.GetUnit(passer).MaxHp, match.GetUnit(passer).Hp);

        // It works there now.
        EntityId station = match.AddBuilding(SideId.Cyan, new DefinitionId("berries_station"), food.Position + new Vector3(-4f, 0f, 0f));
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [passer], station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(passer).Hp < match.GetUnit(passer).MaxHp, 15f), "They let it gather.");

        // Far away it is safe, and they are back where they live.
        TestOrders.Move(match, [passer], food.Position + new Vector3(-24f, 0f, 0f));
        TestMatches.RunTicks(match, 300);
        Assert.True(match.TryGetUnit(passer, out UnitState runner) && runner.IsAlive, "They hunted it down.");
        Assert.All(TestWildlife.Animals(match), animal => Assert.True(Vector3.Distance(animal.Position, food.Position) < 4f));
    }

    [Fact]
    public void TheyEatAPartOfItAndFollowFoodOnTheGroundToAnother()
    {
        Match match = Begin(out DepositState food);
        DepositState other = match.GetDeposit(match.AddDeposit(_berries, new Vector3(22f, 0f, -10f), 100));
        TestMatches.RunTicks(match, 20 * 40);
        Assert.Equal(90, food.RemainingYield);

        match.AddPile(_berries, food.Position + new Vector3(8f, 0f, -6f), 3, 300f);
        Assert.True(TestMatches.RunUntil(match, () => match.AnimalGroups.Single().Food == other.Id, 60f), "They stayed.");
        Assert.Empty(match.Piles);
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void OneLeavesMeatAndTwoThatAreLeftAreFiveAfterTheNextStorm()
    {
        Match match = Begin(out _);
        TestWildlife.Kill(match, TestWildlife.Animals(match)[0]);
        Assert.Equal(6, TestWildlife.OnGround(match, _meat));

        PassStorm(match, 1);
        Assert.Equal(5, TestWildlife.Animals(match).Length);

        // With all but one gone there are never more.
        foreach (UnitState animal in TestWildlife.Animals(match)[1..])
        {
            TestWildlife.Kill(match, animal);
        }

        PassStorm(match, 2);
        Assert.Single(TestWildlife.Animals(match));
        Assert.Null(match.FindGoodsError());
    }

    private static void PassStorm(Match match, int number)
    {
        match.StageWeather(WeatherPhase.Storm, secondsLeft: 0.1f, number);
        TestMatches.RunTicks(match, 5);
    }

    private static Match Begin(out DepositState food)
    {
        Match match = TestWildlife.Begin(TestWildlife.Strong, _boars);
        food = match.GetDeposit(match.AddDeposit(_berries, new Vector3(8f, 0f, 0f), 100));
        match.StageWildlife(_boars.Unit, food.Position);
        return match;
    }
}
