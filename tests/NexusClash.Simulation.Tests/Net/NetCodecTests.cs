using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Net;

/// <summary>What the LAN Host sends decodes to what it encoded, and a cut packet fails cleanly.</summary>
public sealed class NetCodecTests
{
    public static TheoryData<int> Ticks => new() { 0, 60, 600, 1800 };

    [Theory]
    [MemberData(nameof(Ticks))]
    public void BotDuelViewsRoundTripForEveryViewer(int ticks)
    {
        MatchRunner runner = BotMatches.Create(seed: 7);
        List<TickEvent> events = new();
        for (int i = 0; i < ticks; i++)
        {
            events.AddRange(runner.Step().Events);
        }

        foreach (Viewer viewer in new[] { Viewer.Of(SideId.Cyan), Viewer.Of(SideId.Orange), Viewer.Spectator })
        {
            MatchView view = Observer.Observe(runner.Match, viewer);
            IReadOnlyList<TickEvent> seen = Observer.FilterEvents(events, null, view);

            var decoded = MatchSnapshot.Decode(MatchSnapshot.Encode(view, [.. seen]));

            Assert.Equal(view with { Fog = null }, decoded.View);
            Assert.Equal(seen, decoded.Events);
            Assert.Equal(view.Tick, decoded.Tick);
        }
    }

    [Fact]
    public void EveryTickEventKindRoundTrips()
    {
        MatchOutcome outcome = new(true, new TeamId(1), false, MatchEndReason.Surrendered, [[SideId.Cyan], [SideId.Orange, SideId.Lime]], 900);
        TickEvent[] events =
        [
            new ShotFired(3, SideId.Cyan, new Vector3(1, 2, 3), new EntityId(4), new EntityId(5), new Vector3(6, 7, 8), ShotResult.Hit),
            new ShotFired(3, SideId.Orange, Vector3.One, EntityId.None, new EntityId(5), Vector3.UnitX, ShotResult.Missed),
            new UnseenShot(3, SideId.Orange, Vector3.UnitY, new EntityId(5), ShotResult.Blocked),
            new EntityDamaged(4, SideId.Orange, Vector3.UnitZ, new EntityId(9), EntityId.None, 12, 30),
            new EntityDestroyed(5, SideId.Orange, Vector3.UnitY, new EntityId(9)),
            new CombatStopped(6, SideId.Cyan, Vector3.Zero, new EntityId(4), CombatStop.MagazineEmpty),
            new SideDefeated(7, SideId.Orange, Vector3.Zero, 2, MatchEndReason.HqDestroyed),
            new MatchEnded(8, SideId.Cyan, Vector3.Zero, outcome),
            new ConstructionFinished(9, SideId.Lime, Vector3.UnitX, new EntityId(11)),
            new HqDamaged(9, SideId.Cyan, Vector3.UnitZ, new EntityId(1), 25),
            new UnitProduced(10, SideId.Cyan, Vector3.One, new EntityId(12), new EntityId(13)),
            new BuildingExploded(11, SideId.Cyan, Vector3.UnitX, new EntityId(14)),
            new GoodsStolen(12, SideId.Orange, Vector3.UnitZ, new EntityId(16), new DefinitionId("wood"), 8),
            new RobberyStarted(12, SideId.Orange, Vector3.UnitZ, new EntityId(16)),
            new AbilityBlast(12, SideId.Orange, Vector3.UnitZ, new EntityId(15), Vector3.One, 1.5f),
            new OfferMade(13, SideId.Orange, Vector3.UnitZ, new EntityId(17), null),
            new OfferEnded(13, SideId.Orange, Vector3.UnitZ, new EntityId(17), SideId.Cyan, OfferEnd.Lapsed),
            new DealEnded(14, SideId.Orange, Vector3.UnitZ, new EntityId(18), SideId.Cyan, DealEnd.Robbed, SideId.Lime),
            new MapEventTurned(15, SideId.Neutral, Vector3.UnitZ, new DefinitionId("long_barge"), true),
            new TechnologyFinished(15, SideId.Orange, default, null, ResearchBranch.Survival, 2, false),
            new StudyBegan(15, SideId.Orange, default, new DefinitionId("great_dome")),
            new StudiesLost(16, SideId.Orange, Vector3.UnitZ, 2),
            new RockBlownUp(16, SideId.Orange, Vector3.UnitX),
            new PitFellIn(16, SideId.Orange, Vector3.UnitZ, new EntityId(19)),
            new StatecraftNews(18, SideId.Cyan, Vector3.UnitX, StatecraftNewsKind.PortClosed, SideId.Orange, new DefinitionId("wood")),
            new CartTaken(18, SideId.Cyan, Vector3.UnitX, new EntityId(20), SideId.Orange),
            new EarNews(18, SideId.Orange, Vector3.UnitZ, new EntityId(19), EarNewsKind.Unpaid),
            new LeverPulled(18, SideId.Orange, Vector3.UnitZ, new EntityId(22), NexusClash.Simulation.Weather.WeatherLever.WorseEast),
            new LevyCalled(18, SideId.Orange, Vector3.UnitZ, 7),
            new BorderCrossed(17, SideId.Orange, Vector3.UnitX, SideId.Cyan, true, false),
            new GroundStruck(16, SideId.Orange, Vector3.UnitZ, new EntityId(19), 2, 16f),
            new DriveInDanger(16, SideId.Orange, Vector3.UnitZ, new EntityId(20), HasCracked: true),
            new PostTaken(16, SideId.Orange, Vector3.UnitZ, new EntityId(21), SideId.Cyan),
        ];

        using PacketWriter writer = new();
        TickEventCodec.WriteAll(writer, events);
        using PacketReader reader = new(writer.ToArray());

        Assert.Equal(events, TickEventCodec.ReadAll(reader));
        Assert.False(reader.HasRemaining);
    }

    [Fact]
    public void OrdersRoundTripWithTheirTag()
    {
        MatchOrder[] orders =
        [
            MatchOrder.GroupMove(MatchOrderKind.AttackMove, SideId.Orange, [new(3), new(4), new(9)], new Vector3(1.5f, 0f, -2f), 1.25f, 0.5f),
            MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Cyan, [new(7)], new EntityId(12)) with { Value = MatchOrder.QueuedFlag },
            MatchOrder.PlaceBuilding(SideId.Cyan, new DefinitionId("robot_factory"), new BuildPlacement(-4, 57, BuildRotation.Deg270)),
            MatchOrder.EnqueueUnit(SideId.Lime, new EntityId(22), new DefinitionId("combat_robot")),
            MatchOrder.SetAutoRearm(SideId.Cyan, [new(1), new(2)], true),
            MatchOrder.ForUnits(MatchOrderKind.GatherPile, SideId.Cyan, [new(3), new(5)], new EntityId(31)),
            MatchOrder.ForUnits(MatchOrderKind.Steal, SideId.Cyan, [new(3), new(5)], new EntityId(31)),
            MatchOrder.Clear(SideId.Cyan, [new(3), new(5)], new ClearArea(new Vector3(2f, 0f, -7.5f), 12.25f, 3f, 31_550)),
            MatchOrder.Clear(SideId.Cyan, [new(3), new(5)], ClearArea.Of(new ClearStroke(20, [new(-12, 60), new(300, -7), new(301, -900)]))),
            MatchOrder.SetCranked(SideId.Lime, new EntityId(8), true),
            MatchOrder.SwitchRecipe(SideId.Cyan, new EntityId(8), new DefinitionId("slag_bricks")),
            MatchOrder.SetPaidArrivals(SideId.Cyan, new EntityId(9), false),
            MatchOrder.CastAbility(SideId.Cyan, new EntityId(7), AbilitySlot.Support, new Vector3(3f, 0f, 4f), new EntityId(12), choice: 3),
            MatchOrder.SetBuyLine(SideId.Cyan, new DefinitionId("wood"), 20, new Credits(1250)),
            MatchOrder.Carry(SideId.Cyan, [new(3), new(5)], to: new EntityId(12), from: new EntityId(8), new DefinitionId("planks")),
            MatchOrder.Surrender(SideId.Magenta),
            MatchOrder.ChooseBillLine(SideId.Cyan, new EntityId(3), 2, new DefinitionId("metal")), // A kind past 255.
            MatchOrder.UpgradeHome(SideId.Cyan, new EntityId(9), UpgradeKind.Stove),
            MatchOrder.MakeOffer(SideId.Cyan, new OfferTerms(SideId.Lime, [OfferItem.Of(new DefinitionId("coal"), 30), OfferItem.Places(4)], [OfferItem.Of(new DefinitionId("bread"), 40)], 5, OfferRisk.Receiver) { Port = SideId.Magenta }),
            MatchOrder.MuteOffers(SideId.Cyan, SideId.Lime, true),
            MatchOrder.Study(SideId.Cyan, new EntityId(9), new DefinitionId("waystations")),
            MatchOrder.MoveStudy(SideId.Cyan, new DefinitionId("waystations"), 3),
        ];

        uint tag = 40;
        foreach (MatchOrder order in orders)
        {
            using PacketWriter writer = new();
            OrderCodec.Write(writer, new TaggedOrder(new OrderTag(++tag), order));
            using PacketReader reader = new(writer.ToArray());

            TaggedOrder decoded = OrderCodec.Read(reader);

            Assert.Equal(new OrderTag(tag), decoded.Tag);
            Assert.Equal(order with { Units = [] }, decoded.Order with { Units = [] });
            Assert.Equal(order.Units, decoded.Order.Units);
            Assert.False(reader.HasRemaining);
        }
    }

    [Fact]
    public void AnOrderNamingMoreUnitsThanTheWireAllowsFailsToDecode()
    {
        var units = new EntityId[OrderCodec.MaxUnits + 1];
        for (int i = 0; i < units.Length; i++)
        {
            units[i] = new EntityId(i + 1);
        }

        using PacketWriter writer = new();
        OrderCodec.Write(writer, new TaggedOrder(new OrderTag(1), MatchOrder.SetAutoRearm(SideId.Cyan, units, true)));
        using PacketReader reader = new(writer.ToArray());

        Assert.Throws<InvalidDataException>(() => OrderCodec.Read(reader));
    }

    [Fact]
    public void OrderOutcomesRoundTrip()
    {
        OrderOutcome[] outcomes =
        [
            new(new OrderTag(1), MatchOrderKind.PlaceBuilding, OrderRejection.None, new EntityId(31), 1, 0),
            OrderOutcome.Refuse(new OrderTag(2), MatchOrderKind.Attack, OrderRejection.InvalidTarget, 3),
            OrderOutcome.Refuse(new OrderTag(3), MatchOrderKind.Carry, OrderRejection.NoRoomForGoods, 1), // Past 255.
        ];

        foreach (OrderOutcome outcome in outcomes)
        {
            using PacketWriter writer = new();
            OrderOutcomeCodec.Write(writer, outcome);
            using PacketReader reader = new(writer.ToArray());

            Assert.Equal(outcome, OrderOutcomeCodec.Read(reader));
        }
    }

    [Fact]
    public void TheHandshakeRoundTripsAndCarriesBothVersions()
    {
        var handshake = Handshake.Current("1.2.3");
        using PacketWriter writer = new();
        handshake.Write(writer);
        using PacketReader reader = new(writer.ToArray());

        var decoded = Handshake.Read(reader);

        Assert.Equal(handshake, decoded);
        Assert.Equal(SimulationVersion.Current, decoded.SimulationVersion);
        Assert.Equal(Simulation.MapGeneration.MapGenerator.Version, decoded.MapGeneratorVersion);
    }

    [Fact]
    public void PlacementQueriesAndAnswersRoundTrip()
    {
        PlacementQuery query = new(TestMatches.Station, new BuildPlacement(20, 18, BuildRotation.Deg270));
        PlacementAnswer answer = new(query, 412, PlacementRejection.BlockedByUnit, [new EntityId(7), new EntityId(12)]);

        Assert.Equal(query, RoundTrip(writer => PlacementQueryCodec.Write(writer, query), PlacementQueryCodec.ReadQuery));
        Assert.Equal(answer, RoundTrip(writer => PlacementQueryCodec.Write(writer, answer), PlacementQueryCodec.ReadAnswer));
    }

    private static T RoundTrip<T>(System.Action<PacketWriter> write, System.Func<PacketReader, T> read)
    {
        using PacketWriter writer = new();
        write(writer);
        PacketReader reader = new(writer.ToArray());
        T decoded = read(reader);
        reader.ExpectEnd();
        return decoded;
    }

    [Fact]
    public void EveryCutOfASnapshotFailsToDecodeCleanly()
    {
        MatchRunner runner = BotMatches.Create(seed: 11);
        List<TickEvent> events = new();
        for (int i = 0; i < 300; i++)
        {
            events.AddRange(runner.Step().Events);
        }

        MatchView view = Observer.Observe(runner.Match, Viewer.Of(SideId.Cyan));
        byte[] bytes = MatchSnapshot.Encode(view, [.. Observer.FilterEvents(events, null, view)]);

        for (int length = 0; length < bytes.Length; length += 1 + (length / 16))
        {
            byte[] cut = bytes.Take(length).ToArray();
            Assert.Throws<InvalidDataException>(() => MatchSnapshot.Decode(cut));
        }

        byte[] longer = [.. bytes, 0];
        Assert.Throws<InvalidDataException>(() => MatchSnapshot.Decode(longer));
    }
}
