using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>A Bot whose Faction steals, and one that is robbed: the shipped Blackquill in the west against the Clankers in the east.</summary>
public sealed class BotThiefTests
{
    private static readonly Vector3 _crowHq = new(-30f, 0f, 0f);
    private static readonly Vector3 _robotHq = new(30f, 0f, 0f);
    private static readonly Vector3 _farStation = new(20f, 0f, -22f);
    private static readonly GoodAmounts _wealth = ShippedGoods.Of(wood: 100, ore: 100, metal: 60, ammo: 60);

    [Fact]
    public void ItsThievesFindAnUnguardedStationAndRobItAgainAndAgain()
    {
        Stage stage = Staged(SideId.Cyan, thieves: 2);
        EntityId station = AddStation(stage.Match, _farStation);

        stage.Run(70f);

        Assert.True(stage.Thefts.Count(theft => theft.From == station) >= 3, $"Robbed {stage.Thefts.Count} times.");
        Assert.True(TestMatches.GoodsOf(stage.Match, SideId.Cyan).Wood >= 8);
    }

    [Fact]
    public void WhenFightersComeItPullsItsThievesBackAndRobsAnotherBuilding()
    {
        Stage stage = Staged(SideId.Cyan, thieves: 2);
        Match match = stage.Match;
        EntityId near = AddStation(match, new Vector3(4f, 0f, -22f));
        EntityId other = match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, new Vector3(6f, 0f, 24f));
        Discover(match, near);
        Discover(match, other);
        TestMatches.SetGoods(match, SideId.Orange, _wealth);
        Assert.True(stage.RunUntil(() => stage.Thefts.Count == 2, 40f), "They stole nothing.");
        EntityId first = stage.Thefts[0].From;
        Vector3 guarded = match.GetBuilding(first).Position;
        for (int i = 0; i < 3; i++)
        {
            Armed(match, guarded + new Vector3(9f, 0f, i - 1f));
        }

        stage.Thefts.Clear();
        stage.Run(60f);

        Assert.Equal(2, match.Units.Count(unit => unit.Side == SideId.Cyan && unit.Stealing != null));
        Assert.Contains(stage.Thefts, theft => theft.From == (first == near ? other : near));
        Assert.DoesNotContain(stage.Thefts, theft => theft.From == first);
    }

    [Fact]
    public void ItsThievesLeaveABuildingWithNothingToTake()
    {
        Stage stage = Staged(SideId.Cyan, thieves: 1);
        Match match = stage.Match;
        EntityId station = AddStation(match, new Vector3(-4f, 0f, -20f));
        EntityId factory = match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, new Vector3(8f, 0f, 22f));
        Discover(match, station);
        Discover(match, factory);
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(metal: 40));

        stage.Run(60f);

        Assert.Contains(stage.Thefts, theft => theft.From == factory);
    }

    [Fact]
    public void ItTrainsAFewThievesAndSpendsTheRestOnHookblades()
    {
        Stage stage = Staged(SideId.Cyan, thieves: 0, workers: 12);
        Match match = stage.Match;
        match.AddBuilding(SideId.Cyan, ShippedBlackquill.BoardingSchool, _crowHq + new Vector3(8f, 0f, 9f));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 30, metal: 12, shinies: 4));

        stage.Run(60f);

        Assert.Equal(match.FactionOf(SideId.Cyan).BotPlan.Thieves, CountOf(match, ShippedBlackquill.Pilferer));
        Assert.Equal(2, CountOf(match, ShippedBlackquill.Hookblade));
        Assert.Equal(0, TestMatches.GoodsOf(match, SideId.Cyan).Shinies);
    }

    /// <summary>The thief robs a Station further from the HQ than what the Bot defends anyway.</summary>
    [Fact]
    public void ARobbedBotSendsFightersAfterAThiefItSeesAndCallsThemBack()
    {
        Stage stage = Staged(SideId.Orange, thieves: 0);
        Match match = stage.Match;
        EntityId station = AddStation(match, new Vector3(16f, 0f, -20f));
        TestMatches.SetGoods(match, SideId.Orange, _wealth);
        EntityId[] robots = [Armed(match, _robotHq + new Vector3(-9f, 0f, -9f)), Armed(match, _robotHq + new Vector3(-9f, 0f, -7f))];
        EntityId thief = match.SpawnUnit(SideId.Cyan, ShippedBlackquill.Pilferer, new Vector3(12f, 0f, -20f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Steal, [thief], station).Succeeded);

        Assert.True(stage.RunUntil(() => !match.Units.Any(unit => unit.Id == thief), 60f), "The thief got away with it.");
        stage.Run(25f);

        Assert.Equal(2, robots.Count(id => match.Units.Any(unit => unit.Id == id && Vector3.Distance(unit.Position, _robotHq) < 18f)));
    }

    [Fact]
    public void ARobbedBotSendsAnotherFighterAfterAThiefWhoseHuntersDied()
    {
        Stage stage = Staged(SideId.Orange, thieves: 0);
        Match match = stage.Match;
        EntityId station = AddStation(match, new Vector3(16f, 0f, -20f));
        EntityId[] hunters = [Armed(match, _robotHq + new Vector3(-9f, 0f, -9f)), Armed(match, _robotHq + new Vector3(-9f, 0f, -7f))];
        EntityId thief = match.SpawnUnit(SideId.Cyan, ShippedBlackquill.Pilferer, new Vector3(12f, 0f, -20f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Steal, [thief], station).Succeeded);
        Assert.True(stage.RunUntil(() => hunters.All(IsAfterIt), 10f), "Nobody hunted the thief.");

        foreach (EntityId hunter in hunters)
        {
            TestHeroes.Kill(match, hunter, SideId.Orange);
        }

        EntityId third = Armed(match, _robotHq + new Vector3(-9f, 0f, 7f));

        Assert.True(stage.RunUntil(() => IsAfterIt(third), 3f), "The third fighter stayed at home.");

        bool IsAfterIt(EntityId fighter) => match.GetUnit(fighter).Weapon is { Order: CombatOrder.Attacking } weapon && weapon.Target.Id == thief;
    }

    private static int CountOf(Match match, DefinitionId unit) =>
        match.Units.Count(each => each.Side == SideId.Cyan && each.IsAlive && each.Definition == unit);

    /// <summary>A Combat robot with a full Magazine.</summary>
    private static EntityId Armed(Match match, Vector3 at)
    {
        EntityId robot = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, at);
        match.SetAmmo(robot, 24);
        return robot;
    }

    /// <summary>Has a Crow worker, which then goes to work, see <paramref name="building"/>, so its Side knows of it.</summary>
    private static void Discover(Match match, EntityId building)
    {
        match.SpawnUnit(SideId.Cyan, ShippedBlackquill.Worker, match.GetBuilding(building).Position + new Vector3(0f, 0f, 4f));
        match.Fog.Refresh();
        Assert.True(match.Fog.HasDiscovered(SideId.Cyan, building));
    }

    /// <summary>An enemy Wood Station with a Deposit beside it.</summary>
    private static EntityId AddStation(Match match, Vector3 at)
    {
        match.AddDeposit(ShippedGoods.Wood, at + new Vector3(0f, 0f, -5f), 200);
        return match.AddBuilding(SideId.Orange, TestMatches.Station, at);
    }

    /// <summary>Both HQs in Fog of war, with the Bot playing <paramref name="bot"/> alone.</summary>
    private static Stage Staged(SideId bot, int thieves, int workers = 1)
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { MapSize = new Vector2(80f, 64f), Factions = [ShippedBlackquill.Id, TestFactions.Clankers] };
        Match match = new(settings, ShippedDefinitions.For(settings.Factions), TestMaps.FlatPathfinder(80, 64));
        match.AddBuilding(SideId.Cyan, ShippedBlackquill.Hq, _crowHq);
        match.AddBuilding(SideId.Orange, TestMatches.Hq, _robotHq);
        for (int i = 0; i < workers; i++)
        {
            match.SpawnUnit(SideId.Cyan, ShippedBlackquill.Worker, _crowHq + new Vector3(4f + (i % 4), 0f, -3f + (i / 4)));
        }

        for (int i = 0; i < thieves; i++)
        {
            match.SpawnUnit(SideId.Cyan, ShippedBlackquill.Pilferer, _crowHq + new Vector3(8f, 0f, i));
        }

        TestMatches.SetGoods(match, SideId.Cyan, []);
        TestMatches.SetGoods(match, SideId.Orange, _wealth);
        MatchBot player = new(bot);
        return new Stage(match, new MatchRunner(match, [player], record: false));
    }

    private sealed record Stage(Match Match, MatchRunner Runner)
    {
        /// <summary>What was stolen from Orange so far.</summary>
        public List<GoodsStolen> Thefts { get; } = [];

        public void Run(float seconds) => RunUntil(() => false, seconds);

        public bool RunUntil(Func<bool> done, float seconds)
        {
            for (int tick = 0; tick < seconds * TickRate.TicksPerSecond && !done(); tick++)
            {
                Thefts.AddRange(Runner.Step().Events.OfType<GoodsStolen>());
            }

            return done();
        }
    }
}
