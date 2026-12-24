using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Views;

/// <summary>What each viewer knows of Units that Retrain, on the Host, over LAN, in a keyframe and in a Replay.</summary>
public sealed class InsideUnitsTests
{
    [Fact]
    public void OnlyTheOwnTeamKnowsWhoIsInside()
    {
        Match match = WithOneInsideAndOneWaiting(out EntityId yard, out EntityId inside, out _);

        MatchView own = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        MatchView enemy = Observer.Observe(match, Viewer.Of(SideId.Orange));

        Assert.False(own.TryGetUnit(inside, out _));
        Assert.True(own.TryGetBuilding(yard, out BuildingView mine));
        InteriorView interior = mine.Detail!.Interior!;
        Assert.Equal(TestRetraining.Places, interior.Places);
        Assert.False(interior.IsClosed);
        InsideUnitView unit = Assert.Single(interior.Units);
        Assert.Equal((inside, TestRetraining.Villager, TestRetraining.Pikeman), (unit.Id, unit.Definition, unit.Job!.Value));
        Assert.InRange(unit.Progress, 0.01f, 0.99f);
        Assert.InRange(unit.RemainingSeconds, 0.1f, TestRetraining.PikemanSeconds);
        Assert.False(enemy.TryGetUnit(inside, out _));
        Assert.True(enemy.TryGetBuilding(yard, out BuildingView theirs));
        Assert.Null(theirs.Detail);
    }

    [Fact]
    public void AUnitInsideGivesNoSight()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard, fogOfWar: true, definitions: BlindYards());
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(3f, 0f, 0f));
        Vector3 beside = new(6f, 0f, 0f);
        TestMatches.RunTicks(match, 1);
        Assert.True(match.Fog.IsVisible(SideId.Cyan, beside));

        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, unit);
        TestRetraining.AwaitInside(match, unit);
        TestMatches.RunTicks(match, 1);

        Assert.False(match.Fog.IsVisible(SideId.Cyan, beside));
    }

    [Fact]
    public void AWaitingUnitSaysWhatItWaitsFor()
    {
        Match match = WithOneInsideAndOneWaiting(out EntityId yard, out _, out EntityId waiting);

        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));

        Assert.True(view.TryGetUnit(waiting, out UnitView unit));
        Assert.Equal(
            new UnitActivity(UnitActivityKind.WaitingToRetrain, TestRetraining.Yard, Job: TestRetraining.Slinger),
            unit.Detail!.Activity);
        Assert.Equal(TestRetraining.Slinger, unit.Detail.JobAfterOrders);
        Assert.Equal(new RoutePoint(MatchOrderKind.Retrain, match.GetBuilding(yard).Position), unit.Detail.Route!.Current);
        Assert.False(unit.Detail.IsIdle);
    }

    [Fact]
    public void TheWireCarriesUnitsInsideAndTheRetrainOrder()
    {
        Match match = WithOneInsideAndOneWaiting(out EntityId yard, out _, out EntityId waiting);
        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));

        var decoded = MatchSnapshot.Decode(MatchSnapshot.Encode(view, []));
        MatchOrder order = MatchOrder.Retrain(SideId.Cyan, [waiting], yard, TestRetraining.Pikeman) with { Value = MatchOrder.QueuedFlag };
        using PacketWriter writer = new();
        OrderCodec.Write(writer, new TaggedOrder(new OrderTag(3), order));
        using PacketReader reader = new(writer.ToArray());
        TaggedOrder sent = OrderCodec.Read(reader);

        Assert.Equal(view with { Fog = null }, decoded.View);
        Assert.Equal(order with { Units = [] }, sent.Order with { Units = [] });
        Assert.Equal(order.Units, sent.Order.Units);
    }

    [Fact]
    public void TheOwnTeamLearnsThatAUnitDiedInside()
    {
        Match match = WithOneInsideAndOneWaiting(out EntityId yard, out EntityId inside, out _);

        TickResult result = TestDamage.Destroy(match, yard);

        Assert.Contains(EventsFor(SideId.Cyan), gone => gone.Entity == inside);
        Assert.DoesNotContain(EventsFor(SideId.Orange), gone => gone.Entity == inside);

        System.Collections.Generic.IEnumerable<EntityDestroyed> EventsFor(SideId side) =>
            Observer.FilterEvents(result.Events, null, Observer.Observe(match, Viewer.Of(side))).OfType<EntityDestroyed>();
    }

    [Fact]
    public void AKeyframeKeepsTheTrainingGoing()
    {
        Match match = WithOneInsideAndOneWaiting(out _, out EntityId inside, out _);
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        Match fresh = TestRetraining.OnFlatGround(out _);

        fresh.RestoreKeyframe(keyframe);
        TestMatches.RunTicks(match, 200);
        TestMatches.RunTicks(fresh, 200);

        Assert.Equal(TestRetraining.Pikeman, fresh.GetUnit(inside).Definition);
        Assert.Equal(match.ComputeStateHash(), fresh.ComputeStateHash());
    }

    [Fact]
    public void AReplayPlaysARetrainBackInSync()
    {
        Match match = TestRetraining.OnGeneratedMap();
        MatchRunner runner = new(match, []);
        EntityId[] villagers = [.. match.Units.Where(unit => unit.Side == SideId.Cyan).Select(unit => unit.Id)];
        Vector3 hq = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
        Vector3 near = Enumerable.Range(0, 16)
            .Select(i => hq + new Vector3(9f * (float)SimMath.Cos(i * SimMath.Pi / 8), 0f, 9f * (float)SimMath.Sin(i * SimMath.Pi / 8)))
            .First(at => match.CheckPlacement(SideId.Cyan, TestRetraining.Yard, at).IsValid);
        match.Submit(SideId.Cyan, MatchOrder.PlaceBuilding(SideId.Cyan, TestRetraining.Yard, match.CheckPlacement(SideId.Cyan, TestRetraining.Yard, near).Placement));
        runner.Step();
        EntityId yard = match.Buildings.Single(building => building.Definition == TestRetraining.Yard).Id;
        match.Submit(SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Build, SideId.Cyan, villagers, yard));
        for (int i = 0; i < 900 && !match.GetBuilding(yard).IsOperational; i++)
        {
            runner.Step();
        }

        match.Submit(SideId.Cyan, MatchOrder.DebugAddGoods(SideId.Cyan, 100));
        match.Submit(SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, villagers, yard, TestRetraining.Slinger));
        runner.Run(12 * TickRate.TicksPerSecond);
        Assert.Contains(match.Units, unit => unit.Definition == TestRetraining.Slinger);
        Assert.NotEmpty(match.UnitsInside);
        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, Simulation.MapGeneration.MapGenerator.Version, "test", 0, [], match.Tick, false, null, MatchEndReason.None);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header)));

        ReplayPlayback playback = new(replay, TestRetraining.OnGeneratedMap());
        playback.PlayToEnd();

        Assert.False(playback.IsOutOfSync);
        Assert.Equal(replay.Hashes.Count, playback.VerifiedHashCount);
        Assert.Equal(match.UnitsInside.Select(unit => unit.Id), playback.Match.UnitsInside.Select(unit => unit.Id));
    }

    /// <summary>A match with a Villager a second into becoming a Pikeman and one waiting for Goods to become a Slinger.</summary>
    private static Match WithOneInsideAndOneWaiting(out EntityId yard, out EntityId inside, out EntityId waiting)
    {
        Match match = TestRetraining.OnFlatGround(out yard);
        TestMatches.SetGoods(match, SideId.Cyan, TestRetraining.PikemanCost);
        inside = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(4f, 0f, 0f));
        waiting = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(4f, 0f, 1.5f));
        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, inside);
        TestRetraining.Retrain(match, yard, TestRetraining.Slinger, waiting);
        TestRetraining.AwaitInside(match, inside);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        return match;
    }

    private static MatchDefinitions BlindYards()
    {
        MatchDefinitions definitions = TestRetraining.With(TestMatches.Definitions());
        return definitions.With(buildings: [.. definitions.Buildings.Select(building => building with { SightRange = 0f })]);
    }
}
