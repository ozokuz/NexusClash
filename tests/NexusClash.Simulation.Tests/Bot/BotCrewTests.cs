using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>The Bot crews the buildings of a Faction that has crews (<see cref="TestCrews"/>), and of the shipped Elarans.</summary>
public sealed class BotCrewTests
{
    private const float MaxSeconds = 420f;

    [Fact]
    public void TheBotSendsOneWorkerIntoAFactoryWhoseGoodIsShort()
    {
        Match match = Staged(workers: 5, metal: 0, out EntityId bloomery);

        Run(match, 12f);

        Assert.Equal(1, CountInside(match, bloomery));
    }

    [Fact]
    public void TheBotKeepsItsOnlyGathererOutside()
    {
        Match match = Staged(workers: 1, metal: 0, out EntityId bloomery);

        List<MatchOrder> orders = Run(match, 12f);

        Assert.Equal(0, CountInside(match, bloomery));
        Assert.DoesNotContain(orders, order => order.Kind == MatchOrderKind.Crew);
    }

    [Fact]
    public void AWorkerLetOutForAnEmptyStationIsNotSentBackIn()
    {
        Match match = Staged(workers: 0, metal: 0, out EntityId bloomery);
        AddStation(match, TestMatches.Station, ShippedGoods.Wood, new Vector3(-6f, 0f, 12f));
        AddStation(match, TestMatches.OreStation, ShippedGoods.Ore, new Vector3(6f, 0f, 12f));
        TestCrews.CrewWith(match, bloomery, TestRetraining.Villager, 1);
        match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(-6f, 0f, 8f));

        List<MatchOrder> orders = Run(match, 12f);

        Assert.Equal(0, CountInside(match, bloomery));
        Assert.Single(orders, order => order.Kind == MatchOrderKind.ReleaseCrew);
    }

    [Fact]
    public void TheBotLetsACrewGoOnceItsGoodIsPlenty()
    {
        Match match = Staged(workers: 5, metal: 500, out EntityId bloomery);
        TestCrews.CrewWith(match, bloomery, TestRetraining.Villager, 2);

        List<MatchOrder> orders = Run(match, 5f);

        Assert.Equal(0, CountInside(match, bloomery));
        Assert.DoesNotContain(orders, order => order.Kind == MatchOrderKind.Crew);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(200, false)]
    public void MoreWorkersJoinOnlyWhileTheGoodHoldsUpFighters(int metal, bool join)
    {
        Match match = Staged(workers: 11, metal, out EntityId bloomery);
        match.AddBuilding(SideId.Cyan, TestRetraining.Yard, new Vector3(0f, 0f, 12f));

        int most = 0;
        Run(match, 15f, () => most = System.Math.Max(most, CountInside(match, bloomery)));

        Assert.Equal(join, most > 1);
    }

    /// <summary>A Hookblade needs both Metal and Shinies, and the Side has neither.</summary>
    [Fact]
    public void MoreWorkersJoinBothFactoriesWhoseGoodsHoldUpAFighterTogether()
    {
        Match match = BlackquillStage.OnFlatGround();
        match.AddBuilding(SideId.Cyan, ShippedBlackquill.BoardingSchool, new Vector3(0f, 0f, 12f));
        EntityId[] factories = [match.AddBuilding(SideId.Cyan, ShippedBlackquill.Smithy, Vector3.Zero), match.AddBuilding(SideId.Cyan, ShippedBlackquill.FencesStall, new Vector3(-12f, 0f, 0f))];
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 60, ore: 200, crystal: 200));
        for (int i = 0; i < 14; i++)
        {
            match.SpawnUnit(SideId.Cyan, ShippedBlackquill.Worker, new Vector3(-8f + (i % 4), 0f, 6f + (i / 4)));
        }

        int[] most = new int[2];
        Run(match, 8f, () => most = [.. most.Zip(factories, (before, factory) => System.Math.Max(before, CountInside(match, factory)))]);

        Assert.All(most, crew => Assert.True(crew > 1, $"At most {crew} inside."));
    }

    [Fact]
    public void AllButOneLeaveOnceTheGoodHoldsUpNoFighter()
    {
        Match match = Staged(workers: 5, metal: 0, out EntityId bloomery);
        TestCrews.CrewWith(match, bloomery, TestRetraining.Villager, 3);

        Run(match, 3f);

        Assert.Equal(1, CountInside(match, bloomery));
    }

    [Fact]
    public void AThreatenedTowerGetsOneOfTheReserveUntilItIsCalm()
    {
        Match match = Staged(workers: 4, metal: 200, out _);
        EntityId tower = match.AddBuilding(SideId.Cyan, TestCrews.Watchtower, new Vector3(-6f, 0f, -12f));
        for (int i = 0; i < 2; i++)
        {
            match.SpawnUnit(SideId.Cyan, TestRetraining.Slinger, new Vector3(-10f + i, 0f, -8f));
        }

        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);
        runner.Run(3 * TickRate.TicksPerSecond);
        Assert.Equal(0, CountInside(match, tower));

        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(2f, 0f, -18f));
        AwaitTrue(runner, () => CountInside(match, tower) == 1, 12f);

        match.Submit(SideId.Orange, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Orange, [enemy], new Vector3(20f, 0f, 14f), 1f, 0.5f));
        AwaitTrue(runner, () => CountInside(match, tower) == 0, 12f);
        Assert.Equal(2, match.Units.Count(unit => unit.Side == SideId.Cyan && unit.Definition == TestRetraining.Slinger));
    }

    [Fact]
    public void TheElaranBotCrewsItsSmelterAndManaWellAndStillAttacks()
    {
        MatchRunner runner = BotMatches.Create(4242, factions: [ShippedElarans.Id, TestFactions.Clankers]);
        MatchBot elarans = runner.Sources.OfType<MatchBot>().Single(bot => runner.Match.FactionOf(bot.Side).Id == ShippedElarans.Id);
        HashSet<DefinitionId> crewed = [];

        for (int tick = 0; tick < MaxSeconds * TickRate.TicksPerSecond && (elarans.LaunchCount == 0 || crewed.Count < 2); tick++)
        {
            runner.Step();
            foreach (BuildingState building in runner.Match.Buildings)
            {
                if (building.Side == elarans.Side && building.AutomaticFactory != null && CountInside(runner.Match, building.Id) > 0)
                {
                    crewed.Add(building.Definition);
                }
            }
        }

        Assert.Equal([ShippedElarans.ManaWell, ShippedElarans.Smelter], crewed.OrderBy(id => id.Value));
        Assert.True(elarans.LaunchCount > 0, $"The Bot launched no attack within {MaxSeconds} s.");
    }

    /// <summary>A base on flat ground with an HQ, a Station and a finished Bloomery, and <paramref name="workers"/> Villagers; plenty of all but Metal.</summary>
    private static Match Staged(int workers, int metal, out EntityId bloomery)
    {
        MatchDefinitions definitions = TestCrews.With(TestRetraining.With(ShippedDefinitions.Create()));
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out bloomery, definitions: definitions);
        TestMatches.SetGoods(match, SideId.Cyan, [.. match.Definitions.Goods.Select(good => new GoodAmount(good.Id, good.Id == ShippedGoods.Metal ? metal : 200))]);
        match.AddBuilding(SideId.Cyan, TestRetraining.Elder, new Vector3(-14f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(18f, 0f, 18f));
        for (int i = 0; i < workers; i++)
        {
            match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(-8f + (i % 4), 0f, 6f + (i / 4)));
        }

        return match;
    }

    private static void AddStation(Match match, DefinitionId station, DefinitionId good, Vector3 at)
    {
        match.AddBuilding(SideId.Cyan, station, at);
        match.AddDeposit(good, at + new Vector3(0f, 0f, 5f), 200);
    }

    private static List<MatchOrder> Run(Match match, float seconds, System.Action? eachTick = null)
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

    private static int CountInside(Match match, EntityId building) => match.UnitsInsideOf(building).Count;

    private static void AwaitTrue(MatchRunner runner, System.Func<bool> condition, float maxSeconds)
    {
        for (int tick = 0; tick < maxSeconds * TickRate.TicksPerSecond && !condition(); tick++)
        {
            runner.Step();
        }

        Assert.True(condition());
    }
}
