using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>The Bot of a Faction that lives off wrecks and has Cranks, on a staged base of the shipped Snaggletooths.</summary>
public sealed class BotScrapTests
{
    private static readonly Vector3 _hq = new(-20f, 0f, 0f);

    [Fact]
    public void WorkersCarryOffAPileNearTheBaseWhileEachStationKeepsOne()
    {
        Match match = Staged(workers: 4, scrap: 0);
        match.AddPile(ShippedGoods.Scrap, new Vector3(-10f, 0f, -8f), 12, 120f);

        List<MatchOrder> orders = Run(match, 40f, () =>
        {
            if (match.Tick > TickRate.TicksPerSecond)
            {
                Assert.All(StationsOf(match), station => Assert.Contains(match.Units, unit => unit.Gathering?.Station == station.Id || unit.Gathering?.StationAfterUnload == station.Id));
            }
        });

        Assert.Empty(match.Piles);
        Assert.Contains(orders, order => order.Kind == MatchOrderKind.GatherPile);

        // The Bot may have spent some on a Hovel already.
        int hovelCost = ShippedDefinitions.Building(ShippedSnaggletooths.Hovel).Cost.Scrap;
        int hovels = match.Buildings.Count(building => building.Definition == ShippedSnaggletooths.Hovel);
        Assert.InRange(match.Goods.Available(SideId.Cyan, GoodsContext.SideWide).Scrap + (hovelCost * hovels), 12, 16);
        Assert.DoesNotContain(match.Units, unit => unit.Side == SideId.Cyan && unit.Gathering is { Phase: GatheringPhase.Idle });
    }

    [Fact]
    public void WorkersStayAwayFromAPileWithEnemyFightersNear()
    {
        Match match = Staged(workers: 4, scrap: 0);
        match.AddPile(ShippedGoods.Scrap, new Vector3(-10f, 0f, -8f), 12, 120f);
        match.SpawnUnit(SideId.Orange, ShippedSnaggletooths.Boomer, new Vector3(-8f, 0f, -10f));

        Assert.DoesNotContain(Run(match, 2f), order => order.Kind == MatchOrderKind.GatherPile);
    }

    [Theory]
    [InlineData(30f, true)]
    [InlineData(48f, false)]
    public void APileTooFarFromTheHqIsLeftAlone(float distance, bool gathered)
    {
        Match match = Staged(workers: 4, scrap: 0);
        Vector3 pile = _hq + new Vector3(distance, 0f, 0f);
        match.AddPile(ShippedGoods.Scrap, pile, 12, 120f);
        match.SpawnUnit(SideId.Cyan, ShippedSnaggletooths.Stabber, pile);

        Assert.Equal(gathered, Run(match, 2f).Exists(order => order.Kind == MatchOrderKind.GatherPile));
    }

    [Fact]
    public void AFactoryWhoseGoodIsShortIsCrankedAndTurnedOffWellBeforeItExplodes()
    {
        Match match = Staged(workers: 6, scrap: 0);
        EntityId workshop = match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.ScrapWorkshop, new Vector3(-20f, 0f, -12f));
        BuildingState state = match.GetBuilding(workshop);
        int lowest = state.MaxHp;
        int cranked = 0;

        List<MatchOrder> orders = Run(match, 90f, () =>
        {
            // What it makes is spent at once, so it stays short.
            TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100, ore: 100, crystal: 0));
            lowest = System.Math.Min(lowest, state.Hp);
            cranked += state.IsCranked ? 1 : 0;
        });

        Assert.True(state.IsAlive);
        Assert.InRange(lowest, state.MaxHp * 0.45f, state.MaxHp * 0.5f);
        Assert.InRange(cranked, 15 * TickRate.TicksPerSecond, 80 * TickRate.TicksPerSecond);
        Assert.True(orders.Count(order => order.Kind == MatchOrderKind.SetCranked) >= 3, "It should Crank again once healed.");
    }

    [Theory]
    [InlineData(200)]
    [InlineData(0)]
    public void AFactoryWithEnoughOfItsGoodOrNothingToMakeItFromIsNotCranked(int goods)
    {
        Match match = Staged(workers: 6, scrap: goods);
        match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.ScrapWorkshop, new Vector3(-20f, 0f, -12f));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(scrap: goods));

        Assert.DoesNotContain(Run(match, 5f), order => order.Kind == MatchOrderKind.SetCranked);
    }

    [Fact]
    public void ACrankedFactoryUnderFireIsTurnedOff()
    {
        Match match = Staged(workers: 6, scrap: 0);
        EntityId workshop = match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.ScrapWorkshop, new Vector3(-20f, 0f, -12f));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100, ore: 100));
        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);
        for (int tick = 0; tick < 30 * TickRate.TicksPerSecond && !match.GetBuilding(workshop).IsCranked; tick++)
        {
            runner.Step();
        }

        Assert.True(match.GetBuilding(workshop).IsCranked);
        EntityId enemy = match.SpawnUnit(SideId.Orange, ShippedSnaggletooths.Stabber, new Vector3(-20f, 0f, -15f));
        TestOrders.For(match, MatchOrderKind.Attack, [enemy], workshop);
        runner.Run(2 * TickRate.TicksPerSecond);

        Assert.True(match.GetBuilding(workshop).UnderAttackRemaining > 0f);
        Assert.False(match.GetBuilding(workshop).IsCranked);
    }

    [Fact]
    public void SpareWorkersBecomeBothKindsOfFighter()
    {
        Match match = Staged(workers: 10, scrap: 60);
        match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.FightPit, new Vector3(-20f, 0f, 12f));

        Run(match, 60f);

        Assert.InRange(CountOf(match, ShippedSnaggletooths.Stabber), 2, 8);
        Assert.InRange(CountOf(match, ShippedSnaggletooths.Boomer), 2, 8);
    }

    /// <summary>A wave takes four whole Units beside the Reserve of two: of half-size fighters, eight.</summary>
    [Theory]
    [InlineData(9, 0)]
    [InlineData(10, 1)]
    public void AWaveOfSmallFightersIsAsStrongAsOneOfWholeUnits(int stabbers, int waves)
    {
        Match match = Staged(workers: 4, scrap: 0);
        for (int i = 0; i < stabbers; i++)
        {
            match.SpawnUnit(SideId.Cyan, ShippedSnaggletooths.Stabber, new Vector3(-16f + (i % 5), 0f, 6f + (i / 5)));
        }

        MatchBot bot = new(SideId.Cyan);
        new MatchRunner(match, [bot], record: false).Run(3 * TickRate.TicksPerSecond);

        Assert.Equal(waves, bot.LaunchCount);
    }

    /// <summary>After heavy losses there is room for many arrivals, so only more homes bring the Side back.</summary>
    [Theory]
    [InlineData(400, true)]
    [InlineData(150, false)]
    public void ARichSideWithFewUnitsBuildsMoreHomesThanItNeedsRoomFor(int wood, bool builds)
    {
        Match match = Staged(workers: 5, scrap: 200);
        match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.FightPit, new Vector3(-20f, 0f, 12f));
        match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.ScrapWorkshop, new Vector3(-20f, 0f, -12f));
        match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.Hovel, new Vector3(-8f, 0f, 12f));
        match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.Hovel, new Vector3(-8f, 0f, -12f));

        Run(match, 45f, () => TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: wood, ore: 20, scrap: 60)));

        Assert.Equal(builds, match.Buildings.Count(building => building.Definition == ShippedSnaggletooths.Hovel) > 2);
    }

    /// <summary>Late in a long match both sides would otherwise keep calling their attacks home for ever: sixteen Stabbers are one wave of eight whole Units then, and no Reserve.</summary>
    [Theory]
    [InlineData("none", 8, 0, true)]
    [InlineData("none", 15, 1, true)]
    [InlineData("0", 15, 0, false)]
    [InlineData("0", 16, 1, false)]
    public void AfterTheTimeInItsPlanTheBotSendsAllItHasInLargeWavesAndLeavesThemOut(string allInAfter, int stabbers, int waves, bool recalled)
    {
        Match match = Staged(workers: 4, scrap: 0, $"factions.snaggletooths.BotPlan.AllInAfterSeconds={allInAfter}");
        for (int i = 0; i < stabbers; i++)
        {
            match.SpawnUnit(SideId.Cyan, ShippedSnaggletooths.Stabber, new Vector3(-16f + (i % 5), 0f, 6f + (i / 5)));
        }

        MatchBot bot = new(SideId.Cyan);
        MatchRunner runner = new(match, [bot], record: false);
        runner.Run(3 * TickRate.TicksPerSecond);
        BuildingState hq = match.GetBuilding(match.StartingHqOf(SideId.Cyan));
        EntityId raider = match.SpawnUnit(SideId.Orange, ShippedSnaggletooths.Stabber, _hq + new Vector3(0f, 0f, -3f));
        TestOrders.For(match, MatchOrderKind.Attack, [raider], hq.Id);
        runner.Run(2 * TickRate.TicksPerSecond);

        Assert.True(hq.Hp < hq.MaxHp);
        Assert.Equal(waves, bot.LaunchCount);
        Assert.Equal(recalled, bot.IsHqRecallActive);
    }

    private static int CountOf(Match match, DefinitionId unit) => match.Units.Count(each => each.Side == SideId.Cyan && each.Definition == unit);

    private static IEnumerable<BuildingState> StationsOf(Match match) =>
        match.Buildings.Where(building => building.Side == SideId.Cyan && match.Definitions.GetBuilding(building.Definition).StationGood != null);

    /// <summary>The Snaggletooths' HQ with a Wood and an Ore Station on flat ground, and <paramref name="workers"/> Workers; plenty of all but Scrap. <paramref name="changes"/> change numbers (<see cref="DefinitionOverrides"/>).</summary>
    private static Match Staged(int workers, int scrap, params string[] changes)
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { FogOfWar = false, MapSize = new Vector2(80f, 64f), Factions = [ShippedSnaggletooths.Id, ShippedSnaggletooths.Id] };
        Match match = new(settings, DefinitionOverrides.With(ShippedDefinitions.For(settings.Factions), changes), TestMaps.FlatPathfinder(80, 64));
        match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.Hq, _hq);
        match.AddBuilding(SideId.Orange, ShippedSnaggletooths.Hq, new Vector3(34f, 0f, 26f));
        AddStation(match, ShippedSnaggletooths.WoodStation, ShippedGoods.Wood, new Vector3(-32f, 0f, 6f));
        AddStation(match, ShippedSnaggletooths.OreStation, ShippedGoods.Ore, new Vector3(-32f, 0f, -8f));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 200, ore: 200, crystal: 200, scrap: scrap));
        for (int i = 0; i < workers; i++)
        {
            match.SpawnUnit(SideId.Cyan, ShippedSnaggletooths.Worker, new Vector3(-26f + (i % 4), 0f, 4f + (i / 4)));
        }

        return match;
    }

    private static void AddStation(Match match, DefinitionId station, DefinitionId good, Vector3 at)
    {
        match.AddBuilding(SideId.Cyan, station, at);
        match.AddDeposit(good, at + new Vector3(0f, 0f, 5f), 200);
    }

    private static List<MatchOrder> Run(Match match, float seconds, Action? eachTick = null)
    {
        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);
        List<MatchOrder> orders = [];
        for (int tick = 0; tick < seconds * TickRate.TicksPerSecond; tick++)
        {
            orders.AddRange(runner.Step().Applied.Select(applied => applied.Order));
            eachTick?.Invoke();
        }

        return orders;
    }
}
