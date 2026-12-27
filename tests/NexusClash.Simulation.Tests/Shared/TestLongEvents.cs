using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Colonies as in <see cref="TestColonies"/>, with one Map event on a ground in the middle, a Side in the west and one in the east.</summary>
internal static class TestLongEvents
{
    public const SideId Cyan = SideId.Cyan;
    public const SideId Orange = SideId.Orange;
    public static readonly DefinitionId Planks = new("planks");
    public static readonly DefinitionId Guard = new("guard");
    /// <summary>A neutral one that walks where it is sent and has no weapon: a wagon, a boar, whatever a test needs.</summary>
    public static readonly DefinitionId Rover = new("rover");

    /// <summary>A neutral fighter.</summary>
    public static readonly DefinitionId Hired = new("hired");

    /// <summary>A Hero whose first combat ability drags every enemy within 5 m to it.</summary>
    public static readonly DefinitionId Puller = new("puller");

    /// <summary>Takes up to 6 of a Good from a building, once.</summary>
    public static readonly DefinitionId Thief = new("thief");

    public static readonly Vector3 Middle = new(4f, 0f, 0f);

    /// <summary>A work that takes Stone and Planks: any contest will do where only the clock or the way of the Goods matters.</summary>
    public static MapEventRecord Barge { get; } = TestMapEvents.Barge with { StaySeconds = 120, Contest = new ShareWork([new(TestColonies.Stone, 60), new(Planks, 20)], 10), Rewards = [], Unanswered = [] };

    public static MapEventsRecord With(params MapEventRecord[] events) => TestMapEvents.Events with
    {
        Times = new CallTimesRecord(FirstSeconds: 30, EverySeconds: 60, FirstCycle: 2, EveryCycles: 1),
        QuietSeconds = 5,
        Open = new OpenCountryRecord { PrizeSeconds = 300, TruceSeconds = 20, StonesSeconds = 30, MostCarts = 4, BrokenPledgeRenown = 1, EventsBetweenReturns = 2 },
        Catalogue = [.. events],
    };

    /// <summary>The start of such a match: the first Calm has only just begun.</summary>
    public static Match Begin(MapEventsRecord events, bool fogOfWar = false, DefinitionId? world = null, MatchFormat format = MatchFormat.OneVsOne, int eventSeed = 5, bool withGlades = false, System.Func<MatchDefinitions, MatchDefinitions>? with = null, params Vector3[] grounds)
    {
        DefinitionId faction = ShippedElarans.Id;
        EnvironmentRecord played = ShippedDefinitions.Create().EnvironmentOrDefault(world ?? TestColonies.ForestWorld).PlayedIn(TestColonies.Mode);
        MatchDefinitions all = (with ?? (same => same))(ShippedDefinitions.Create());
        UnitRecord person = all.GetUnit(new("auditor"));
        all = all.With(
            units: [.. all.Units, person with { Id = Rover, Speed = 3f, MaxHp = 60 }, all.GetUnit(Guard) with { Id = Hired }],
            buildings: [.. all.Buildings, TestPeoples.HutRecord, TestPeoples.LampRecord],
            modes: [.. all.Modes.Select(mode => mode.Id == TestColonies.Mode ? mode with { Events = events, Glades = withGlades ? mode.Glades : null } : mode)]);
        SideId[] sides = [.. MatchFormats.Sides(format)];
        MatchDefinitions reachable = all.ReachableBy([faction], played.RawResources.Select(raw => raw.Good), TestColonies.Mode, played);
        reachable = reachable.With(
            units: [.. reachable.Units, person with { Id = Thief, Speed = 4f, Stealing = new StealingRecord(6, 1f, 1) }],
            buildings: [.. reachable.Buildings.Where(building => building.Id != TestPeoples.Lamp), TestPeoples.LampRecord]);
        Match match = new(
            new MatchStartSettings(format, 7)
            {
                Mode = TestColonies.Mode,
                Environment = played.Id,
                Factions = [.. sides.Select(_ => faction)],
                FogOfWar = fogOfWar,
                MapSize = new Vector2(96f, 96f),
                EventSeed = eventSeed,
            },
            TestDamage.WithAttackers(reachable.With(units: [.. reachable.Units, PullerOf(all.GetUnit(ShippedHeroes.Maren))])),
            TestMaps.FlatPathfinder(96, 96));
        for (int i = 0; i < sides.Length; i++)
        {
            match.StageTier(sides[i], LongTiers.Capital);
            EntityId hq = match.AddBuilding(sides[i], match.FactionOf(sides[i]).Hq, HomeOf(sides[i]));
            match.Stores!.At(hq)!.Haulers = 0;
        }

        foreach (Vector3 ground in grounds.Length > 0 ? grounds : [Middle])
        {
            match.AddEventGround(ground, 8);
        }

        TestMatches.RunTicks(match, 1);
        return match;
    }

    private static UnitRecord PullerOf(UnitRecord hero)
    {
        AbilityRecord[] abilities = [.. hero.Hero!.Abilities.Select(ability => ability with { Id = new DefinitionId($"test_{ability.Id}") })];
        abilities[(int)AbilitySlot.FirstCombat] = TargetCaster.Cast(new MagnetPull(5f, 1f, 4f), AbilityTargeting.Self) with { CastRange = 0f };
        return hero with { Id = Puller, Hero = new HeroRecord([.. abilities]) };
    }

    /// <summary>The same with the event open.</summary>
    public static Match Open(MapEventRecord what, bool fogOfWar = false, DefinitionId? world = null, MatchFormat format = MatchFormat.OneVsOne, params Vector3[] grounds)
    {
        Match match = Begin(With(what), fogOfWar, world, format, grounds: grounds);
        Call(match);
        return match;
    }

    /// <summary>An event with <paramref name="contest"/> and nothing else to it.</summary>
    public static MapEventRecord Of(ContestRules contest, int seconds = 120) => Barge with { Contest = contest, StaySeconds = seconds };

    /// <summary>Puts the clock before the Rumour, and once that went round to the end of the Storm, and waits for the Call.</summary>
    public static void Call(Match match)
    {
        match.StageWeather(WeatherPhase.Omen, 60f, match.Weather!.Number);
        Assert.True(TestMatches.RunUntil(match, () => TestMapEvents.Seen(match, null).Current != null, 100f), "Nobody heard of it.");
        match.StageWeather(WeatherPhase.Storm, 2f, match.Weather.Number);
        Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent?.Contest != null, 600f), "It was never called.");
    }

    public static Vector3 HomeOf(SideId side) => side switch
    {
        SideId.Cyan => new Vector3(-36f, 0f, 0f),
        SideId.Orange => new Vector3(38f, 0f, 0f),
        _ => new Vector3(((int)side - 2) * 30f, 0f, 36f),
    };

    /// <summary>So many <paramref name="unit"/> of <paramref name="side"/> in a row at <paramref name="at"/>; its Workers for null.</summary>
    public static EntityId[] Units(Match match, SideId side, int count, Vector3 at, DefinitionId? unit = null) =>
        [.. Enumerable.Range(0, count).Select(i => match.SpawnUnit(side, unit ?? TestColonies.WorkerOf(match), at + new Vector3(0f, 0f, i * 0.9f)))];

    public static EntityId Depot(Match match, SideId side, Vector3 at, params GoodAmount[] goods)
    {
        EntityId depot = match.AddBuilding(side, TestColonies.Depot, at);
        match.Stores!.At(depot)!.Haulers = 0;
        match.StageGoods(depot, StoreRole.Depot, [.. goods]);
        return depot;
    }

    public static EntityId IdOf(Match match) => match.CurrentEvent?.Id ?? match.LeftOpenEvent?.Id ?? EntityId.None;

    public static OrderRejection Attend(Match match, SideId side, int spot, params EntityId[] units) => TestMatches.Order(match, side, MatchOrder.AttendEvent(side, units, IdOf(match), spot)).Rejection;

    public static OrderRejection Deliver(Match match, SideId side, DefinitionId good, params EntityId[] units) => TestMatches.Order(match, side, MatchOrder.DeliverToEvent(side, units, IdOf(match), good)).Rejection;

    public static OrderRejection Choose(Match match, SideId side, int choice, Vector3 point = default) => TestMatches.Order(match, side, MatchOrder.ChooseAtEvent(side, IdOf(match), choice, point)).Rejection;

    public static T Seen<T>(Match match, SideId? viewer)
        where T : ContestView => Assert.IsType<T>((TestMapEvents.Seen(match, viewer).Current ?? TestMapEvents.Seen(match, viewer).LeftOpen)!.Contest);

    /// <summary>Runs for <paramref name="seconds"/>, and fails in the first tick in which Goods appeared or vanished.</summary>
    public static void Run(Match match, float seconds)
    {
        for (int tick = 0; tick < seconds * TickRate.TicksPerSecond; tick++)
        {
            TestMatches.RunTicks(match, 1);
            Assert.Null(match.FindGoodsError());
        }
    }

    /// <summary>What lies on the ground, Good by Good.</summary>
    public static GoodAmounts OnGround(Match match) => GoodAmounts.Create([.. match.Piles.Select(pile => new GoodAmount(pile.Good, pile.Amount))]);
}
