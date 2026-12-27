using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Matches in <see cref="TestDeals"/>'s Match mode with Map events and nothing else that moves Credits, on flat ground with one place for them in the middle.</summary>
internal static class TestMapEvents
{
    public const int FirstCall = 30;
    public const int Every = 60;
    public const int Rumour = 10;
    public const int Stay = 40;
    public const int Room = 12;
    public const int PerTrip = 4;

    /// <summary>Two holds of <see cref="Room"/>, for Wood and Ore. The first 4 crates pay the price, the next twice and the last four times that; without any the Goods cost a fifth more.</summary>
    public static MapEventRecord Barge { get; } = new()
    {
        Id = new("test_barge"),
        Kind = MapEventKind.Goods,
        RumourSeconds = Rumour,
        StaySeconds = Stay,
        Places = [PlaceSharing.Everyone, PlaceSharing.OnePerSide],
        Contest = new FillHolds(Holds: 2, Room, PerTrip, LeastPrice: 5, MostPrice: 20),
        Rewards = [new PayPerCrate([new CrateStep(4, 1000), new CrateStep(4, 2000), new CrateStep(4, 4000)])],
        Unanswered = [new PlayCardOnGoods(new CardRecord { Id = new("test_barge_price"), Target = CardTargetKind.Good, Effects = [new MovePrice(1200)], Seconds = 15 })],
    };

    public static MapEventsRecord Events { get; } = new()
    {
        Times = new CallTimesRecord(FirstCall, Every),
        RareTimes = new CallTimesRecord(FirstCall * 2, Every * 2),
        RestlessTimes = new CallTimesRecord(FirstCall, Every),
        DeckSize = 20,
        QuietSeconds = 3,
        PutDownSeconds = 60f,
        StoryPerMille = 1000,
        LatestStoryStart = 3,
        SmallPrizePerMille = 500,
        LargePrizePerMille = 1500,
        Catalogue = [Barge],
    };

    /// <summary>The deck of a match in which <see cref="Barge"/> comes under <paramref name="count"/> names.</summary>
    public static MapEventsRecord Several(int count) => Events with
    {
        Catalogue = [.. Enumerable.Range(1, count).Select(i => Barge with { Id = new DefinitionId($"test_barge_{i}"), Unanswered = [] })],
    };

    /// <summary><see cref="Events"/> with only <paramref name="only"/>.</summary>
    public static MapEventsRecord With(MapEventRecord only) => Events with { Catalogue = [only] };

    public static Match OnFlatGround(MapEventsRecord? events = null, MatchFormat format = MatchFormat.OneVsOne, int eventSeed = 5, System.Func<EconomyRecord, EconomyRecord>? edit = null, GladesRecord? glades = null, System.Func<MatchDefinitions, MatchDefinitions>? with = null)
    {
        MatchDefinitions from = TestDeals.Definitions(economy => economy with { Contracts = null, SettlementSeconds = 1000, ShelfDriftPerMille = 0 });
        from = (with ?? (same => same))(from);
        from = from.With(modes:
        [
            .. from.Modes.Select(mode => mode.Economy is not EconomyRecord economy ? mode
                : mode with { Glades = glades, Events = events ?? (glades == null ? Events : null), Economy = (edit ?? (same => same))(economy), Victory = TestEconomy.VictoryOf((edit ?? (same => same))(economy)) }),
        ]);
        MatchModeRecord played = from.Modes.Single(mode => mode.Economy != null);
        Match match = new(
            new MatchStartSettings(format, 7) { Mode = played.Id, MapSize = new(64f, 64f), FogOfWar = true, EventSeed = eventSeed },
            from,
            TestMaps.FlatPathfinder(64, 64));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(18f, 0f, 18f), 1000);
        match.AddDeposit(ShippedGoods.Ore, new Vector3(-18f, 0f, 18f), 1000);
        if (events != null || glades == null)
        {
            match.AddEventGround(glades == null ? Vector3.Zero : new Vector3(0f, 0f, 24f), 4);
        }

        foreach (SideId side in MatchFormats.Sides(format))
        {
            TestMatches.SetGoods(match, side, ShippedGoods.Of(wood: 40, ore: 40));
        }

        return match;
    }

    /// <summary>A building of <paramref name="side"/> 6 m from the ground, for each Side in another direction, and <paramref name="count"/> Workers beside it.</summary>
    public static EntityId[] Workers(Match match, SideId side, int count)
    {
        Vector3 way = SimMath.Direction((int)side * SimMath.Pi / 2.0);
        match.AddBuilding(side, TestMatches.Shed, way * 9f);
        return [.. Enumerable.Range(0, count).Select(i => match.SpawnUnit(side, TestMatches.Worker, (way * 13f) + (new Vector3(-way.Z, 0f, way.X) * i * 1.5f)))];
    }

    public static OrderRejection Deliver(Match match, SideId side, DefinitionId good, params EntityId[] units) =>
        TestMatches.Order(match, side, MatchOrder.DeliverToEvent(side, units, Seen(match, null).Current?.Id ?? EntityId.None, good)).Rejection;

    /// <summary>The Map events as <paramref name="viewer"/> knows them, a Spectator for null.</summary>
    public static MapEventsView Seen(Match match, SideId? viewer) => TestDeals.Seen(match, viewer).Events!;

    public static FillHoldsView Holds(Match match) => Assert.IsType<FillHoldsView>(Seen(match, null).Current!.Contest);

    /// <summary>Runs until <paramref name="seconds"/> of the match have passed.</summary>
    public static void RunTo(Match match, float seconds) => TestMatches.RunTicks(match, (int)((seconds * TickRate.TicksPerSecond) - match.Tick));
}
