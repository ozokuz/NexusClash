using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.People;

/// <summary>People of a Long Combined colony eat, go without and recover.</summary>
public sealed class MealTests
{
    private static readonly DefinitionId _rations = new("rations");
    private static readonly DefinitionId _berries = new("berries");
    private const int MealSeconds = 60;

    /// <summary>A colony where a meal lasts one minute, with exactly <paramref name="goods"/> in its HQ.</summary>
    private static Match Begin(GoodAmounts goods, DefinitionId? faction = null, params string[] changes)
    {
        Match match = TestColonies.Begin(faction, tier: LongTiers.Settlement, changes: [$"modes.long_combined.People.MealSeconds={MealSeconds}", "modes.long_combined.People.HungryAfterSeconds=20", .. changes]);
        TestMatches.SetGoods(match, SideId.Cyan, goods);
        return match;
    }

    private static GoodAmounts Rations(int amount) => [new(_rations, amount)];

    private static int RationsLeft(Match match) => match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, _rations);

    private static int Hungry(Match match) => match.FoodOf(SideId.Cyan)!.Value.Hungry;

    [Fact]
    public void EveryWorkerWalksToTheHqForOneMealInEachMealTime()
    {
        Match match = Begin(Rations(100), changes: "buildings.elaran_hq.Housing=5");
        EntityId far = TestColonies.WorkerBeside(match, TestColonies.HqOf(match), new Vector3(20f, 0f, 0f));
        Vector3 stood = match.GetUnit(far).Position;
        int away = 0;

        // The first meal comes within one and a half meal times, and each later one a meal time after the one before.
        TestMatches.RunUntil(match, () => { away += match.GetUnit(far).NeedTrip != null ? 1 : 0; return false; }, MealSeconds * 5f);

        Assert.InRange(100 - RationsLeft(match), 5 * 4, 5 * 5);
        Assert.True(away > 0);
        Assert.InRange(Vector3.Distance(match.GetUnit(far).Position, stood), 0f, match.GetUnit(far).NeedTrip == null ? 3f : 30f);
        Assert.Equal(0, Hungry(match));
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void OnlyAFewLeaveForAMealTogetherEvenWhenEverybodyIsHungry()
    {
        Match match = Begin([]);
        for (int i = 0; i < 16; i++)
        {
            TestColonies.WorkerBeside(match, TestColonies.HqOf(match), new Vector3(16f, 0f, i - 8f));
        }

        TestMatches.RunTicks(match, TickRate.TicksPerSecond * MealSeconds * 2);
        Assert.Equal(20, Hungry(match));

        TestMatches.SetGoods(match, SideId.Cyan, Rations(60));
        int most = 0;
        Assert.True(TestMatches.RunUntil(match, () => { most = System.Math.Max(most, match.Units.Count(unit => unit.NeedTrip != null)); return Hungry(match) == 0; }, 120f));
        Assert.InRange(most, 1, 5);
    }

    [Fact]
    public void WithoutFoodPeopleWorkAtHalfSpeedAndNobodyArrivesOrDiesUntilThereIsSomeAgain()
    {
        Match match = Begin([]);
        match.AddBuilding(SideId.Cyan, new DefinitionId("house"), new Vector3(-20f, 0f, 12f));
        UnitState worker = match.GetUnit(TestColonies.WorkersOf(match)[0]);
        int people = match.UnitCountOf(SideId.Cyan);
        Assert.Equal(match.MoodStepOf(SideId.Cyan)!.WorkSpeed, match.WorkerSpeedOf(worker));

        TestMatches.RunTicks(match, TickRate.TicksPerSecond * MealSeconds * 4);

        Assert.Equal(0.5f, match.WorkerSpeedOf(worker));
        Assert.Equal(people, match.UnitCountOf(SideId.Cyan));
        Assert.All(match.Units, unit => Assert.Equal(unit.MaxHp, unit.Hp));

        TestMatches.SetGoods(match, SideId.Cyan, Rations(60));
        Assert.True(TestMatches.RunUntil(match, () => Hungry(match) == 0 && match.UnitCountOf(SideId.Cyan) > people, 120f));
        Assert.Equal(match.MoodStepOf(SideId.Cyan)!.WorkSpeed, match.WorkerSpeedOf(worker));
    }

    [Fact]
    public void ASideWithoutWorkersGetsOneBackWithoutAMealInStore()
    {
        Match match = Begin([], changes: "modes.long_combined.People.WorkersWithoutMeal=1");
        foreach (EntityId worker in TestColonies.WorkersOf(match))
        {
            match.GetUnit(worker).TakeDamage(10000);
        }

        TestMatches.RunTicks(match, TickRate.TicksPerSecond * 240);

        Assert.Single(TestColonies.WorkersOf(match));
    }

    [Fact]
    public void AMealBreakDoesNotEndTheJobItInterrupts()
    {
        Match match = Begin([new(_rations, 60), new(TestColonies.Planks, 40), new(TestColonies.Stone, 40), new(ShippedGoods.Metal, 20), new(ShippedGoods.Wood, 60)]);
        EntityId deposit = match.AddDeposit(ShippedGoods.Wood, new Vector3(8f, 0f, 0f), 900);
        EntityId station = match.AddBuilding(SideId.Cyan, new DefinitionId("wood_station"), new Vector3(3f, 0f, 0f));
        EntityId[] workers = TestColonies.WorkersOf(match);
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, workers[..2], station).Succeeded);
        EntityId depot = TestColonies.Construct(match, TestColonies.Depot, new Vector3(-20f, 0f, 14f), workers[2..], maxSeconds: 200f);

        TestMatches.RunTicks(match, TickRate.TicksPerSecond * MealSeconds * 3);

        Assert.False(match.GetBuilding(depot).IsUnderConstruction);
        Assert.All(workers[..2], id => Assert.Equal(station, match.GetUnit(id).Gathering!.Station));
        Assert.True(match.GetDeposit(deposit).RemainingYield < 900);
        Assert.Null(match.FindGoodsError());
    }

    [Theory]
    [InlineData(10f, false)]
    [InlineData(34f, true)]
    public void ACrewEatsInsideNearAnHqAndSendsOneAtATimeWhereNoneIsNear(float away, bool goesOut)
    {
        Match match = Begin(Rations(100));
        EntityId sawmill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-20f + away, 0f, 0f));
        EntityId[] crew = TestColonies.Crew(match, sawmill);
        HashSet<int> inside = [];

        TestMatches.RunUntil(match, () => { inside.Add(crew.Count(id => match.UnitsInsideOf(sawmill).Any(unit => unit.Id == id))); return false; }, MealSeconds * 3f);

        Assert.Equal(goesOut ? [1, 2] : [2], inside.Order());
        Assert.Equal(0, Hungry(match));
    }

    /// <summary>A crew far from any food sends nobody out into a Storm, and whoever was out for a meal when the bell rang goes back in.</summary>
    [Fact]
    public void ACrewGoesHungryRatherThanOutIntoAStorm()
    {
        Match match = Begin(Rations(100));
        EntityId sawmill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(14f, 0f, 0f));
        EntityId[] crew = TestColonies.Crew(match, sawmill);
        match.StageWeather(WeatherPhase.Omen);
        Assert.True(TestMatches.RunUntil(match, () => crew.Any(id => match.Units.Any(unit => unit.Id == id && unit.NeedTrip != null)), MealSeconds * 2f));

        Assert.True(TestWeather.Ring(match).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, sawmill, crew), 60f));
        match.StageWeather(WeatherPhase.Storm);
        int hungry = 0;
        while (match.IsStormOn)
        {
            TestMatches.RunTicks(match, 1);
            Assert.True(TestColonies.AreInside(match, sawmill, crew) || !match.IsStormOn);
            hungry = System.Math.Max(hungry, match.UnitsInsideOf(sawmill).Count(match.IsHungry));
        }

        Assert.True(hungry > 0);
        Assert.True(TestMatches.RunUntil(match, () => Hungry(match) == 0, MealSeconds * 3f));
    }

    /// <summary>A fighter lives by its Pack: it fills that by itself outside, and as the crew of a tower it eats what is brought or goes for it. Never both.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(10f)]
    [InlineData(34f)]
    public void AFighterEatsOneMealInEachMealTimeOutsideAndInACrew(float? towerAway)
    {
        Match match = Begin(Rations(100), changes: ["buildings.elaran_hq.Housing=1", $"modes.long_combined.Supply.MealSeconds={MealSeconds}"]);
        foreach (EntityId worker in TestColonies.WorkersOf(match))
        {
            match.GetUnit(worker).TakeDamage(1000);
        }

        EntityId mage = match.SpawnUnit(SideId.Cyan, ShippedElarans.Mage, new Vector3(-20f + (towerAway ?? 8f), 0f, 4f));
        if (towerAway is float away)
        {
            EntityId tower = match.AddBuilding(SideId.Cyan, ShippedElarans.ArcaneTower, new Vector3(-20f + away, 0f, 0f));
            Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [mage], tower).Succeeded);
        }

        int hungry = 0;
        TestMatches.RunUntil(match, () => { hungry += Hungry(match); return false; }, MealSeconds * 5.5f);

        Assert.Equal(mage, Assert.Single(match.Units.Concat(match.UnitsInside), unit => unit.Side == SideId.Cyan).Id);
        Assert.InRange(match.Stores!.Ledger[GoodsFlow.Eaten, match.Stores.IndexOf(_rations)], 4, 5);
        Assert.InRange(hungry, 0, 60 * TickRate.TicksPerSecond);
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>No Pack holds Bread, so a fighter of a crew eats it at the table.</summary>
    [Fact]
    public void AFighterOfACrewGoesForBreadWhenThereIsNothingElse()
    {
        Match match = Begin([new(new DefinitionId("bread"), 100)], changes: $"modes.long_combined.Supply.MealSeconds={MealSeconds}");
        EntityId mage = match.SpawnUnit(SideId.Cyan, ShippedElarans.Mage, new Vector3(14f, 0f, 4f));
        EntityId tower = match.AddBuilding(SideId.Cyan, ShippedElarans.ArcaneTower, new Vector3(14f, 0f, 0f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [mage], tower).Succeeded);
        match.SetFed(mage, 10f);

        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Any(unit => unit.Id == mage && match.IsHungry(unit)), 30f));
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Any(unit => unit.Id == mage && !match.IsHungry(unit)), 60f));
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void OneOfACrewWhoIsOutForAMealKeepsItsPlaceUntilTheCrewIsLetGo()
    {
        Match match = Begin(Rations(100));
        EntityId sawmill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(14f, 0f, 0f));
        EntityId[] crew = TestColonies.Crew(match, sawmill);
        EntityId away = default;
        Assert.True(TestMatches.RunUntil(match, () => (away = match.Units.FirstOrDefault(unit => crew.Contains(unit.Id) && unit.NeedTrip != null)?.Id ?? default) != default, MealSeconds * 2f));

        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [away], sawmill).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Units.Any(unit => crew.Contains(unit.Id) && unit.NeedTrip != null), MealSeconds * 2f));
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.ReleaseCrew(SideId.Cyan, sawmill, [])).Succeeded);
        TestMatches.RunTicks(match, 30 * TickRate.TicksPerSecond);

        Assert.Empty(match.UnitsInsideOf(sawmill));
        Assert.All(crew, id => Assert.True(match.GetUnit(id).Crewing.IsNone));
    }

    /// <summary>A post with one place would be empty at each meal, so its keeper counts for a while, but only as long as it means to come back.</summary>
    [Fact]
    public void APostWithOnePlaceIsKeptWhileItsKeeperIsOutForAMeal()
    {
        Match match = Begin(Rations(100), changes: "modes.long_combined.People.KeeperAwaySeconds=40");
        EntityId tower = match.AddBuilding(SideId.Cyan, TestWatches.Watchtower, new Vector3(20f, 0f, 0f));
        Assert.Null(match.WatchRangeOf(match.GetBuilding(tower)));
        EntityId keeper = TestWatches.Man(match, tower);
        float? range = match.WatchRangeOf(match.GetBuilding(tower));
        bool IsOut() => match.Units.Any(unit => unit.Id == keeper);
        bool IsKept() => match.WatchRangeOf(match.GetBuilding(tower)) != null;
        Assert.True(TestMatches.RunUntil(match, IsOut, MealSeconds * 2f));
        while (IsOut())
        {
            Assert.Equal(range, match.WatchRangeOf(match.GetBuilding(tower)));
            TestMatches.RunTicks(match, 1);
        }

        Assert.True(TestMatches.RunUntil(match, IsOut, MealSeconds * 2f));
        Assert.True(TestOrders.Move(match, SideId.Cyan, [keeper], new Vector3(18f, 0f, 9f)).Succeeded);
        TestMatches.RunTicks(match, 1);
        Assert.False(IsKept());

        // One that can't get back in time leaves it empty in the end.
        TestOrders.For(match, MatchOrderKind.Crew, [keeper], tower);
        Assert.True(TestMatches.RunUntil(match, () => !IsOut(), 20f));
        Assert.True(TestMatches.RunUntil(match, IsOut, MealSeconds * 2f));
        Vector3 onTheWay = match.GetUnit(keeper).Position;
        int ticks = 0;
        while (IsKept() && ticks++ < 60 * TickRate.TicksPerSecond)
        {
            match.GetUnit(keeper).Position = onTheWay;
            TestMatches.RunTicks(match, 1);
        }

        Assert.InRange(TickRate.SecondsOf(ticks), 38f, 41f);
    }

    [Fact]
    public void TheHungryPickBerriesWhenNoStoreHasAMeal()
    {
        Match match = Begin([]);
        EntityId bushes = match.AddDeposit(_berries, new Vector3(-8f, 0f, 8f), 200);

        Assert.True(TestMatches.RunUntil(match, () => Hungry(match) > 0, MealSeconds * 2f));
        Assert.True(TestMatches.RunUntil(match, () => match.GetDeposit(bushes).RemainingYield < 200 && Hungry(match) == 0, 60f));
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void ALongShiftEatsForTwo()
    {
        Match match = Begin([new(_rations, 200), new(ShippedGoods.Wood, 100)]);
        EntityId sawmill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-10f, 0f, 0f));
        TestColonies.Crew(match, sawmill);
        Assert.Equal(200 * MealSeconds / 6, match.FoodOf(SideId.Cyan)!.Value.Seconds);

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetLongShift(SideId.Cyan, sawmill, true)).Succeeded);

        Assert.Equal(200 * MealSeconds / 8, match.FoodOf(SideId.Cyan)!.Value.Seconds);
    }

    [Fact]
    public void AFactionThatDoesNotEatHasNoFoodAndNoGranary()
    {
        Match match = Begin([], new DefinitionId("clankers"));

        TestMatches.RunTicks(match, TickRate.TicksPerSecond * MealSeconds * 3);

        Assert.Null(match.FoodOf(SideId.Cyan));
        Assert.All(match.Units, unit => Assert.Null(unit.NeedTrip));
        Assert.All(TestColonies.WorkersOf(match), id => Assert.Equal(match.MoodStepOf(SideId.Cyan)!.WorkSpeed, match.WorkerSpeedOf(match.GetUnit(id))));
        Assert.False(match.FactionOf(SideId.Cyan).CanPlace(new DefinitionId("granary")));
        Assert.True(TestColonies.Begin().FactionOf(SideId.Cyan).CanPlace(new DefinitionId("granary")));
    }
}
