using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Views;

/// <summary>What each viewer knows of a crew, on the Host, over LAN and in a Replay.</summary>
public sealed class CrewViewTests
{
    [Fact]
    public void OnlyTheOwnTeamAndSpectatorsSeeTheCrewAndItsSpeed()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId[] crew = TestCrews.CrewWith(match, bloomery, TestRetraining.Villager, 3);

        foreach (Viewer viewer in new[] { Viewer.Of(SideId.Cyan), Viewer.Spectator })
        {
            InteriorView interior = DetailFor(match, viewer, bloomery)!.Interior!;
            Assert.Equal((3, 1.5f), (interior.Places, interior.CrewSpeed));
            Assert.Equal(crew, interior.Units.Select(unit => unit.Id));
            Assert.All(interior.Units, unit => Assert.Null(unit.Job));
        }

        Assert.Null(DetailFor(match, Viewer.Of(SideId.Orange), bloomery));
    }

    [Fact]
    public void AnEmptyBuildingSaysItHasNoCrewAndATowerDoesNot()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId tower = match.AddBuilding(SideId.Cyan, TestCrews.Watchtower, new Vector3(8f, 0f, 0f));
        EntityId yard = match.AddBuilding(SideId.Cyan, TestRetraining.Yard, new Vector3(-8f, 0f, 0f));
        TestMatches.RunTicks(match, 1);

        BuildingDetail empty = DetailFor(match, Viewer.Of(SideId.Cyan), bloomery)!;
        Assert.Equal(ProductionBlock.NoCrew, empty.AutomaticFactory!.Block);
        Assert.Equal(0f, empty.Interior!.CrewSpeed);
        Assert.Equal(1f, DetailFor(match, Viewer.Of(SideId.Cyan), tower)!.Interior!.CrewSpeed);
        Assert.Null(DetailFor(match, Viewer.Of(SideId.Cyan), yard)!.Interior!.CrewSpeed);
    }

    [Fact]
    public void TheTimeLeftFollowsTheSpeed()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId[] crew = TestCrews.CrewWith(match, bloomery, TestRetraining.Villager, 2);
        float together = DetailFor(match, Viewer.Of(SideId.Cyan), bloomery)!.AutomaticFactory!.RemainingSeconds;

        TestCrews.Release(match, bloomery, crew[0]);

        Assert.Equal(together * 2f, DetailFor(match, Viewer.Of(SideId.Cyan), bloomery)!.AutomaticFactory!.RemainingSeconds, 0.05f);
    }

    [Fact]
    public void AUnitOnItsWaySaysWhereItGoes()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId unit = TestCrews.Spawn(match, TestRetraining.Villager, 1, firstX: 10f)[0];
        TestCrews.Crew(match, bloomery, unit);

        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetUnit(unit, out UnitView view));

        Assert.Equal(new UnitActivity(UnitActivityKind.MovingToCrew, TestCrews.Bloomery), view.Detail!.Activity);
        Assert.Equal(new RoutePoint(MatchOrderKind.Crew, Vector3.Zero), view.Detail.Route!.Current);
        Assert.True(view.Detail.EndsWithLoopingOrder);
        Assert.False(view.Detail.IsIdle);
    }

    [Fact]
    public void TheWireCarriesTheCrewAndItsOrders()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId[] crew = TestCrews.CrewWith(match, bloomery, TestRetraining.Villager, 1);
        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));

        Assert.Equal(view with { Fog = null }, MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View);
        foreach (MatchOrder order in new[]
        {
            MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, crew, bloomery) with { Value = MatchOrder.QueuedFlag },
            MatchOrder.ReleaseCrew(SideId.Cyan, bloomery, crew),
            MatchOrder.ReleaseCrew(SideId.Cyan, bloomery, []),
        })
        {
            using PacketWriter writer = new();
            OrderCodec.Write(writer, new TaggedOrder(new OrderTag(3), order));
            using PacketReader reader = new(writer.ToArray());
            MatchOrder sent = OrderCodec.Read(reader).Order;
            Assert.Equal(order with { Units = [] }, sent with { Units = [] });
            Assert.Equal(order.Units, sent.Units);
        }
    }

    [Fact]
    public void AReplayPlaysACrewAndAReleaseBackInSync()
    {
        Match match = OnGeneratedMap();
        MatchRunner runner = new(match, []);
        EntityId[] villagers = [.. match.Units.Where(unit => unit.Side == SideId.Cyan).Select(unit => unit.Id)];
        Vector3 hq = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
        Vector3 near = Enumerable.Range(0, 16)
            .Select(i => hq + new Vector3(9f * (float)SimMath.Cos(i * SimMath.Pi / 8), 0f, 9f * (float)SimMath.Sin(i * SimMath.Pi / 8)))
            .First(at => match.CheckPlacement(SideId.Cyan, TestCrews.Bloomery, at).IsValid);
        match.Submit(SideId.Cyan, MatchOrder.PlaceBuilding(SideId.Cyan, TestCrews.Bloomery, match.CheckPlacement(SideId.Cyan, TestCrews.Bloomery, near).Placement));
        runner.Step();
        EntityId bloomery = match.Buildings.Single(building => building.Definition == TestCrews.Bloomery).Id;
        match.Submit(SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Build, SideId.Cyan, villagers, bloomery));
        for (int i = 0; i < 900 && !match.GetBuilding(bloomery).IsOperational; i++)
        {
            runner.Step();
        }

        match.Submit(SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, villagers, bloomery));
        runner.Run(5 * TickRate.TicksPerSecond);
        Assert.Equal(3, match.UnitsInside.Count);
        match.Submit(SideId.Cyan, MatchOrder.ReleaseCrew(SideId.Cyan, bloomery, [match.UnitsInside[0].Id]));
        runner.Run(10 * TickRate.TicksPerSecond);
        Assert.Equal(2, match.UnitsInside.Count);
        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], match.Tick, false, null, MatchEndReason.None);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header)));

        ReplayPlayback playback = new(replay, OnGeneratedMap());
        playback.PlayToEnd();

        Assert.False(playback.IsOutOfSync);
        Assert.Equal(replay.Hashes.Count, playback.VerifiedHashCount);
        Assert.Equal(match.UnitsInside.Select(unit => unit.Id), playback.Match.UnitsInside.Select(unit => unit.Id));
    }

    private static Match OnGeneratedMap() => TestRetraining.OnGeneratedMap(definitions: TestCrews.With(TestRetraining.With(ShippedDefinitions.Create())));

    private static BuildingDetail? DetailFor(Match match, Viewer viewer, EntityId building)
    {
        Assert.True(Observer.Observe(match, viewer).TryGetBuilding(building, out BuildingView view));
        return view.Detail;
    }
}
